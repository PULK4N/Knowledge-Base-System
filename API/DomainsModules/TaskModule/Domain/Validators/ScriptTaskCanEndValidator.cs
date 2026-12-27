using EventSourcing.Shared.Models;
using Shared.Interfaces;
using TaskModule.Domain.Events;
using TaskModule.Shared;

namespace TaskModule.Domain.Validators;

/// <summary>A script may end without a recorded start, because the runner's start report can get lost.</summary>
public sealed class ScriptTaskCanEndValidator : IPreEventValidator
{
    public EventValidationResult Validate(object stateData, EventPayload payload)
    {
        var taskStateData = (TaskStateData)stateData;
        var script = taskStateData.Scripts.GetValueOrDefault(TaskIdOf(payload.EventData));
        var reason = script switch
        {
            null => "Unknown script.",
            _ when !SequenceProgress.IsInCurrentStep(taskStateData, script) => "The script's step is not running.",
            _ when SequenceProgress.HasEnded(script) => "The script has already ended.",
            _ => null
        };
        return EventValidationResult.FromPayload(payload, nameof(ScriptTaskCanEndValidator), reason is null, reason);
    }

    private static TaskId TaskIdOf(object eventData) => eventData switch
    {
        ScriptTaskSucceededV1 succeeded => succeeded.TaskId,
        ScriptTaskFailedV1 failed => failed.TaskId,
        ScriptTaskTimedOutV1 timedOut => timedOut.TaskId,
        ScriptTaskCouldNotStartV1 couldNotStart => couldNotStart.TaskId,
        ScriptTaskInterruptedV1 interrupted => interrupted.TaskId,
        _ => throw new ArgumentException($"{eventData.GetType().Name} does not end a script.")
    };
}
