using ActionModule.Shared;
using ActionModule.Shared.Models;
using EventSourcing.Core;
using EventSourcing.Shared.Interfaces;
using EventSourcing.Shared.Models;
using SharedModule.Constants;
using TaskModule.Application.DTOs;
using TaskModule.Domain;
using TaskModule.Domain.Events;
using TaskModule.Shared;

namespace TaskModule.Application.Commands;

/// <summary>
/// The runner reports how a script ended, and the same write starts the next step or ends the sequence. False,
/// with nothing written, when the result is already known, because the runner repeats a report it got no answer to.
/// </summary>
public sealed class ReportScriptEndedCommand(StateMachineHandler handler, TaskReader reader) : Command<bool>
{
    /// <summary>The runner sends less; this only keeps an oversized report out of the event history.</summary>
    public const int MaxOutputLength = 20_000;

    public Guid RootTaskId { get; set; }
    public Guid TaskId { get; set; }
    public ScriptOutcome Outcome { get; set; }

    /// <summary>Read only for a failed script.</summary>
    public int ExitCode { get; set; }

    public string Output { get; set; } = string.Empty;

    /// <summary>The runner logs in as an administrator agent outside any sandbox.</summary>
    public override Task<bool> IsAuthorized(Executor executor) =>
        Task.FromResult(executor.IsAdministrator && executor.SandboxSession is null);

    public override Task<bool> CanExecute(Executor executor) =>
        Task.FromResult(RootTaskId != Guid.Empty && TaskId != Guid.Empty && Enum.IsDefined(Outcome));

    protected override async Task<bool> ExecuteInternal(Executor executor)
    {
        var taskStateData = await reader.GetTaskStateData(new TaskId(RootTaskId));
        var script = taskStateData.Scripts.GetValueOrDefault(new TaskId(TaskId))
            ?? throw new InvalidOperationException("Unknown script.");
        if (SequenceProgress.HasEnded(script) || !SequenceProgress.IsInCurrentStep(taskStateData, script))
            return false;

        await handler.ExecuteEvents(
            EventPayload.Create(executor.Id, taskStateData.Id, StateMachineIds.Tasks, EndOf(script.Id)),
            states => SequenceAdvance.Next(executor.Id, (TaskStateData)states[0].StateData));
        return true;
    }

    private IEvent EndOf(TaskId scriptId)
    {
        var output = CleanOutput();
        return Outcome switch
        {
            ScriptOutcome.Succeeded => new ScriptTaskSucceededV1(scriptId, output),
            ScriptOutcome.Failed => new ScriptTaskFailedV1(scriptId, ExitCode, output),
            ScriptOutcome.TimedOut => new ScriptTaskTimedOutV1(scriptId, output),
            ScriptOutcome.CouldNotStart => new ScriptTaskCouldNotStartV1(scriptId, output),
            ScriptOutcome.Interrupted => new ScriptTaskInterruptedV1(scriptId, output),
            _ => throw new ArgumentOutOfRangeException(nameof(Outcome), Outcome, null)
        };
    }

    /// <summary>PostgreSQL cannot store a null character in text or JSON.</summary>
    private string CleanOutput()
    {
        var output = Output.Replace("\0", string.Empty);
        return output.Length <= MaxOutputLength ? output : output[^MaxOutputLength..];
    }
}
