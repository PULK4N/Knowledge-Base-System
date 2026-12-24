using EventSourcing.Shared.Models;
using MemoryModule.Domain.Events;
using Shared.Interfaces;

namespace MemoryModule.Domain.Validators;

public sealed class SandboxSessionCanBeStartedValidator : IPreEventValidator
{
    public EventValidationResult Validate(object stateData, EventPayload payload)
    {
        var memory = (MemoryStateData)stateData;
        var started = (SandboxSessionStartedV1)payload.EventData;
        var reason = started switch
        {
            _ when memory.IsDeleted || memory.ThreadId.Value != Guid.Empty => "The session already exists.",
            _ when started.ThreadId.Value == Guid.Empty => "A thread ID is required.",
            _ when started.ProjectId.Value == Guid.Empty => "A project ID is required.",
            _ when started.SandboxId.Value == Guid.Empty => "A sandbox ID is required.",
            _ when started.AgentId.Value == Guid.Empty => "An agent ID is required.",
            _ => null
        };
        return EventValidationResult.FromPayload(
            payload, nameof(SandboxSessionCanBeStartedValidator), reason is null, reason);
    }
}
