using TaskModule.Domain.Events;
using EventSourcing.Shared.Models;
using Shared.Interfaces;

namespace TaskModule.Domain.Validators;

public sealed class AgentMustBeInCurrentStepValidator : IPreEventValidator
{
    public EventValidationResult Validate(object stateData, EventPayload payload)
    {
        var taskStateData = (TaskStateData)stateData;
        var agent = AgentTaskTarget.Find(taskStateData, payload.EventData);
        string? reason = null;
        if (taskStateData.CurrentStepNumber > 0 && agent is not null)
        {
            if (!SequenceProgress.IsInCurrentStep(taskStateData, agent))
                reason = "The agent does not belong to the active step.";
            else if (payload.EventData is not AgentTaskThreadBoundV1 && agent.CurrentAttempt.ThreadId is null)
                reason = "Bind the agent's session before reporting work.";
            else if (payload.EventData is AgentTaskReopenedV1 && agent.ParentId is { } parentId &&
                     taskStateData.Agents[parentId].CurrentAttempt.IsCompleted)
                reason = "A finished parent cannot reopen a child.";
        }
        return EventValidationResult.FromPayload(payload, nameof(AgentMustBeInCurrentStepValidator),
            reason is null, reason);
    }
}
