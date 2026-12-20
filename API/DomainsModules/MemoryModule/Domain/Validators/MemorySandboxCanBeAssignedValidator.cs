using EventSourcing.Shared.Models;
using MemoryModule.Domain.Events;
using Shared.Interfaces;

namespace MemoryModule.Domain.Validators;

public sealed class MemorySandboxCanBeAssignedValidator : IPreEventValidator
{
    public EventValidationResult Validate(object stateData, EventPayload payload)
    {
        var state = (MemoryStateData)stateData;
        var assignment = (MemorySandboxAssignedV1)payload.EventData;
        var reason = state switch
        {
            { IsDeleted: true } => "The memory has been deleted.",
            { ThreadId.Value: var id } when id == Guid.Empty => "The memory has no thread.",
            { SandboxId: not null } => "The memory already has a sandbox.",
            _ when assignment.ProjectId.Value == Guid.Empty => "A project ID is required.",
            _ when assignment.SandboxId.Value == Guid.Empty => "A sandbox ID is required.",
            _ => null
        };
        return EventValidationResult.FromPayload(
            payload, nameof(MemorySandboxCanBeAssignedValidator), reason is null, reason);
    }
}
