using EventSourcing.Shared.Models;
using Shared.Interfaces;

namespace TaskModule.Domain.Validators;

public sealed class AssignmentMustBeActiveValidator : IPreEventValidator
{
    public EventValidationResult Validate(object stateData, EventPayload payload)
    {
        var taskStateData = (TaskStateData)stateData;
        var valid = taskStateData.Status == TaskRunStatus.Running;
        return EventValidationResult.FromPayload(payload, nameof(AssignmentMustBeActiveValidator), valid,
            valid ? null : "The assignment is already completed.");
    }
}
