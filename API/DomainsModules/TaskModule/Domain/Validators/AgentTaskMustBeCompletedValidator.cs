using EventSourcing.Shared.Models;
using Shared.Interfaces;

namespace TaskModule.Domain.Validators;

public sealed class AgentTaskMustBeCompletedValidator : IPreEventValidator
{
    public EventValidationResult Validate(object stateData, EventPayload payload)
    {
        var task = AgentTaskTarget.Find(stateData, payload.EventData);
        var valid = task is null || task.CurrentAttempt.IsCompleted;
        return EventValidationResult.FromPayload(payload, nameof(AgentTaskMustBeCompletedValidator), valid, valid ? null : "The task is still running.");
    }
}
