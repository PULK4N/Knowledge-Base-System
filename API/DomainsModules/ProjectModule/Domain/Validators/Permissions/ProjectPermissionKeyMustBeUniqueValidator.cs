using EventSourcing.Shared.Models;
using ProjectModule.Domain.Events;
using Shared.Interfaces;

namespace ProjectModule.Domain.Validators;

/// <summary>
/// Keys are unique within one project, ignoring case, and may repeat across projects,
/// so this reads the project's own list instead of using a unique constraint.
/// </summary>
public sealed class ProjectPermissionKeyMustBeUniqueValidator : IPreEventValidator
{
    public EventValidationResult Validate(object stateData, EventPayload payload)
    {
        var key = payload.EventData switch
        {
            ProjectPermissionAddedV1 data => data.Key.Trim(),
            _ => throw new InvalidCastException()
        };
        var taken = ((ProjectStateData)stateData).Permissions.Values
            .Any(existing => string.Equals(existing.Trim(), key, StringComparison.OrdinalIgnoreCase));

        return EventValidationResult.FromPayload(
            payload,
            nameof(ProjectPermissionKeyMustBeUniqueValidator),
            !taken,
            taken ? $"The project already has the permission '{key}'." : null
        );
    }
}
