using EventSourcing.Shared.Models;
using Shared.Interfaces;

namespace AgentTaskModule.Domain.Validators;

public sealed class AgentTaskThreadMustBeUnboundValidator : IPreEventValidator
{
    public EventValidationResult Validate(object stateData, EventPayload payload)
    {
        var task = AgentTaskTarget.Find(stateData, payload.EventData);
        var valid = task is null || task.ThreadId is null;
        return EventValidationResult.FromPayload(payload, nameof(AgentTaskThreadMustBeUnboundValidator), valid, valid ? null : "The task already has a session.");
    }
}
