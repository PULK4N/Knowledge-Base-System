using EventSourcing.Shared.Models;
using Shared.Interfaces;

namespace AgentTaskModule.Domain.Validators;

public sealed class AgentTaskChildrenMustBeFinishedValidator : IPreEventValidator
{
    public EventValidationResult Validate(object stateData, EventPayload payload)
    {
        var task = AgentTaskTarget.Find(stateData, payload.EventData);
        var valid = task is null || !task.HasUnfinishedChildren;
        return EventValidationResult.FromPayload(payload, nameof(AgentTaskChildrenMustBeFinishedValidator), valid, valid ? null : "Some child tasks are still running or their results were not handled.");
    }
}
