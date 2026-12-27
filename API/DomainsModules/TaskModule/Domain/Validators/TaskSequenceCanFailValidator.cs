using EventSourcing.Shared.Models;
using Shared.Interfaces;

namespace TaskModule.Domain.Validators;

public sealed class TaskSequenceCanFailValidator : IPreEventValidator
{
    public EventValidationResult Validate(object stateData, EventPayload payload)
    {
        var taskStateData = (TaskStateData)stateData;
        var valid = SequenceProgress.CurrentStepFinished(taskStateData) &&
            !SequenceProgress.CurrentStepSucceeded(taskStateData);
        return EventValidationResult.FromPayload(payload, nameof(TaskSequenceCanFailValidator), valid,
            valid ? null : "A sequence fails only when its current step has ended with a script that did not succeed.");
    }
}
