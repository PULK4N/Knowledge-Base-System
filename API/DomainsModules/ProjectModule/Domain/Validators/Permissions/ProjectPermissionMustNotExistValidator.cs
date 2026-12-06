using EventSourcing.Shared.Models;
using ProjectModule.Domain.Events;
using Shared.Interfaces;

namespace ProjectModule.Domain.Validators;

public sealed class ProjectPermissionMustNotExistValidator : IPreEventValidator
{
    public EventValidationResult Validate(object stateData, EventPayload payload)
    {
        var permissionId = payload.EventData switch
        {
            ProjectPermissionAddedV1 data => data.PermissionId,
            _ => throw new InvalidCastException()
        };
        var exists = ((ProjectStateData)stateData).Permissions.ContainsKey(permissionId);

        return EventValidationResult.FromPayload(
            payload,
            nameof(ProjectPermissionMustNotExistValidator),
            !exists,
            exists ? $"Project permission '{permissionId.Value}' already exists." : null
        );
    }
}
