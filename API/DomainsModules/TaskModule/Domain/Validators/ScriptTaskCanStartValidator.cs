using EventSourcing.Shared.Models;
using Shared.Interfaces;
using TaskModule.Domain.Events;

namespace TaskModule.Domain.Validators;

public sealed class ScriptTaskCanStartValidator : IPreEventValidator
{
    public EventValidationResult Validate(object stateData, EventPayload payload)
    {
        var taskStateData = (TaskStateData)stateData;
        var script = taskStateData.Scripts.GetValueOrDefault(((ScriptTaskStartedV1)payload.EventData).TaskId);
        var reason = script switch
        {
            null => "Unknown script.",
            _ when !SequenceProgress.IsInCurrentStep(taskStateData, script) => "The script's step is not running.",
            { Status: not ScriptTaskStatus.Waiting } => "The script has already started.",
            _ => null
        };
        return EventValidationResult.FromPayload(payload, nameof(ScriptTaskCanStartValidator), reason is null, reason);
    }
}
