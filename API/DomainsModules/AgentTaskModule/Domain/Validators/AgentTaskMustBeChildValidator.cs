using EventSourcing.Shared.Models;
using Shared.Interfaces;

namespace AgentTaskModule.Domain.Validators;

public sealed class AgentTaskMustBeChildValidator : IPreEventValidator
{
    public EventValidationResult Validate(object stateData, EventPayload payload)
    {
        var task = AgentTaskTarget.Find(stateData, payload.EventData);
        var valid = task is null || task.ParentId is not null;
        return EventValidationResult.FromPayload(payload, nameof(AgentTaskMustBeChildValidator), valid, valid ? null : "The root task has no parent.");
    }
}
