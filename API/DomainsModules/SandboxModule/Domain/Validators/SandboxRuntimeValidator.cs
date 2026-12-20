using EventSourcing.Shared.Models;
using SandboxModule.Domain.Events;
using Shared.Interfaces;

namespace SandboxModule.Domain.Validators;

public sealed class SandboxRuntimeValidator : IPreEventValidator
{
    public EventValidationResult Validate(object stateData, EventPayload payload)
    {
        var state = (SandboxRuntimeStateData)stateData;
        var valid = payload.EventData switch
        {
            SandboxExecutionChangedV1 execution => execution.TaskId.Value != Guid.Empty && (execution.ExecutionId is { } id
                ? id != Guid.Empty && !state.Executions.ContainsKey(execution.TaskId)
                : state.Executions.ContainsKey(execution.TaskId)),
            SandboxProvisionedV1 => true,
            SandboxAgentsReadyV1 ready => !ready.AgentIds.IsDefaultOrEmpty && ready.AgentIds.All(agent => agent.Value != Guid.Empty),
            SandboxThreadAssignedV1 bind => bind.ThreadId != Guid.Empty && state.ReadyAgents.Contains(bind.AgentId) &&
                (!state.ThreadOwners.TryGetValue(bind.ThreadId, out var owner) || owner == bind.AgentId),
            _ => false
        };
        return EventValidationResult.FromPayload(payload, nameof(SandboxRuntimeValidator), valid,
            valid ? null : "Check the current supervisor, ready agents and thread owner.");
    }
}
