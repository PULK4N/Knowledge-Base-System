using ActionModule.Shared;
using ActionModule.Shared.Models;
using EventSourcing.Core;
using EventSourcing.Shared.Models;
using SharedModule.Constants;
using TaskModule.Domain;
using TaskModule.Domain.Events;
using TaskModule.Shared;

namespace TaskModule.Application.Commands;

/// <summary>
/// The runner started a script. False, with nothing written, when the script has already started or ended.
/// </summary>
public sealed class ReportScriptStartedCommand(StateMachineHandler handler, TaskReader reader) : Command<bool>
{
    public Guid RootTaskId { get; set; }
    public Guid TaskId { get; set; }

    /// <summary>The runner logs in as an administrator agent outside any sandbox.</summary>
    public override Task<bool> IsAuthorized(Executor executor) =>
        Task.FromResult(executor.IsAdministrator && executor.SandboxSession is null);

    public override Task<bool> CanExecute(Executor executor) =>
        Task.FromResult(RootTaskId != Guid.Empty && TaskId != Guid.Empty);

    protected override async Task<bool> ExecuteInternal(Executor executor)
    {
        var taskStateData = await reader.GetTaskStateData(new TaskId(RootTaskId));
        var script = taskStateData.Scripts.GetValueOrDefault(new TaskId(TaskId))
            ?? throw new InvalidOperationException("Unknown script.");
        if (script.Status != ScriptTaskStatus.Waiting || !SequenceProgress.IsInCurrentStep(taskStateData, script))
            return false;

        await handler.ExecuteEvents(EventPayload.Create(
            executor.Id, taskStateData.Id, StateMachineIds.Tasks, new ScriptTaskStartedV1(script.Id)));
        return true;
    }
}
