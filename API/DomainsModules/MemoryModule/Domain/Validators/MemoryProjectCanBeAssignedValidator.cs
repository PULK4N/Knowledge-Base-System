using EventSourcing.Shared.Models;
using MemoryModule.Domain.Events;
using Shared.Interfaces;

namespace MemoryModule.Domain.Validators;

public sealed class MemoryProjectCanBeAssignedValidator : IPreEventValidator
{
    public EventValidationResult Validate(object stateData, EventPayload payload)
    {
        var state = (MemoryStateData)stateData;
        var assignment = (MemoryProjectAssignedV1)payload.EventData;
        var reason = state switch
        {
            { IsDeleted: true } => "The memory has been deleted.",
            { ThreadId.Value: var id } when id == Guid.Empty => "The memory has no thread.",
            { ProjectId: not null } => "The memory already has a project.",
            _ when assignment.ProjectId.Value == Guid.Empty => "A project ID is required.",
            _ => null
        };
        return EventValidationResult.FromPayload(
            payload, nameof(MemoryProjectCanBeAssignedValidator), reason is null, reason);
    }
}
