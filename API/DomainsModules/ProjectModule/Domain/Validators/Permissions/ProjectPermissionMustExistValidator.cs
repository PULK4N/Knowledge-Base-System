using EventSourcing.Shared.Models;
using ProjectModule.Domain.Events;
using Shared.Interfaces;

namespace ProjectModule.Domain.Validators;

public sealed class ProjectPermissionMustExistValidator : IPreEventValidator
{
    public EventValidationResult Validate(object stateData, EventPayload payload)
    {
        var permissionId = payload.EventData switch
        {
            ProjectPermissionRemovedV1 data => data.PermissionId,
            _ => throw new InvalidCastException()
        };
        var exists = ((ProjectStateData)stateData).Permissions.ContainsKey(permissionId);

        return EventValidationResult.FromPayload(
            payload,
            nameof(ProjectPermissionMustExistValidator),
            exists,
            exists ? null : $"Project permission '{permissionId.Value}' does not exist."
        );
    }
}
