using EventSourcing.Shared.Models;
using MemoryModule.Domain.Events;
using Shared.Interfaces;

namespace MemoryModule.Domain.Validators;

/// <summary>A child session keeps its task for good; only a free session can join an assignment.</summary>
public sealed class MemoryTaskCanBeAssignedValidator : IPreEventValidator
{
    public EventValidationResult Validate(object stateData, EventPayload payload)
    {
        var memory = (MemoryStateData)stateData;
        var assignment = (MemoryTaskAssignedV1)payload.EventData;
        var reason = memory switch
        {
            { IsDeleted: true } => "The session has been deleted.",
            { TaskId: not null } => "The session already works on a task.",
            { SandboxId: { } sandbox } when sandbox != assignment.SandboxId => "The session belongs to another sandbox.",
            { AgentId: { } agent } when agent != assignment.AgentId => "The session belongs to another agent.",
            _ => null
        };
        return EventValidationResult.FromPayload(payload, nameof(MemoryTaskCanBeAssignedValidator), reason is null, reason);
    }
}
