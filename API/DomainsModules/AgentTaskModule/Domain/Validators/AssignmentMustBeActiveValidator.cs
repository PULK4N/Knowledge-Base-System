using EventSourcing.Shared.Models;
using Shared.Interfaces;

namespace AgentTaskModule.Domain.Validators;

public sealed class AssignmentMustBeActiveValidator : IPreEventValidator
{
    public EventValidationResult Validate(object stateData, EventPayload payload)
    {
        var valid = !((AgentTaskStateData)stateData).Root.IsCompleted;
        return EventValidationResult.FromPayload(payload, nameof(AssignmentMustBeActiveValidator), valid,
            valid ? null : "The assignment is already completed.");
    }
}
