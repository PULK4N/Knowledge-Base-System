using EventSourcing.Shared.Models;
using ProjectModule.Domain.Events;
using Shared.Interfaces;

namespace ProjectModule.Domain.Validators;

/// <summary>An agent account runs in one sandbox of a project, so its results reach one container.</summary>
public sealed class SandboxAgentMustBeUniqueValidator : IPreEventValidator
{
    public EventValidationResult Validate(object stateData, EventPayload payload)
    {
        var (sandboxId, agentId) = payload.EventData switch
        {
            SandboxAddedV1 data => (data.SandboxId, data.AgentId),
            SandboxUpdatedV1 data => (data.SandboxId, data.AgentId),
            _ => throw new InvalidCastException()
        };
        var taken = ((ProjectStateData)stateData).Sandboxes.Values
            .Any(sandbox => sandbox.Id != sandboxId && sandbox.AgentId == agentId);

        return EventValidationResult.FromPayload(
            payload,
            nameof(SandboxAgentMustBeUniqueValidator),
            !taken,
            taken ? "The agent already runs in another sandbox of this project." : null
        );
    }
}
