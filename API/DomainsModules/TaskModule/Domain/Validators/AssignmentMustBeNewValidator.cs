using EventSourcing.Shared.Models;
using Shared.Interfaces;

namespace TaskModule.Domain.Validators;

public sealed class AssignmentMustBeNewValidator : IPreEventValidator
{
    public EventValidationResult Validate(object stateData, EventPayload payload)
    {
        var taskStateData = (TaskStateData)stateData;
        var valid = taskStateData.Steps.Count == 0;
        return EventValidationResult.FromPayload(payload, nameof(AssignmentMustBeNewValidator), valid,
            valid ? null : "This assignment already exists.");
    }
}
