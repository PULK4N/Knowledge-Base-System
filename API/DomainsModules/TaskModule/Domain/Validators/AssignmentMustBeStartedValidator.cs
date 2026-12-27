using EventSourcing.Shared.Models;
using Shared.Interfaces;

namespace TaskModule.Domain.Validators;

public sealed class AssignmentMustBeStartedValidator : IPreEventValidator
{
    public EventValidationResult Validate(object stateData, EventPayload payload)
    {
        var taskStateData = (TaskStateData)stateData;
        var valid = taskStateData.Status != TaskRunStatus.Waiting;
        return EventValidationResult.FromPayload(payload, nameof(AssignmentMustBeStartedValidator), valid,
            valid ? null : "The assignment has not started.");
    }
}
