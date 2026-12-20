using EventSourcing.Shared.Models;
using Shared.Interfaces;

namespace AgentTaskModule.Domain.Validators;

public sealed class AgentTaskMustExistValidator : IPreEventValidator
{
    public EventValidationResult Validate(object stateData, EventPayload payload)
    {
        var valid = AgentTaskTarget.Find(stateData, payload.EventData) is not null;
        return EventValidationResult.FromPayload(payload, nameof(AgentTaskMustExistValidator), valid,
            valid ? null : "The task is not part of this assignment.");
    }
}
