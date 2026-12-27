using EventSourcing.Shared.Models;
using Shared.Interfaces;

namespace TaskModule.Domain.Validators;

public sealed class TaskSequenceCanCompleteValidator : IPreEventValidator
{
    public EventValidationResult Validate(object stateData, EventPayload payload)
    {
        var taskStateData = (TaskStateData)stateData;
        var valid = taskStateData.CurrentStepNumber == taskStateData.Steps.Count &&
            SequenceProgress.CurrentStepSucceeded(taskStateData);
        return EventValidationResult.FromPayload(payload, nameof(TaskSequenceCanCompleteValidator), valid,
            valid ? null : "The final step has not succeeded.");
    }
}
