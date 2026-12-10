using EventSourcing.Shared.Models;
using ProjectModule.Domain.Events;
using Shared.Interfaces;

namespace ProjectModule.Domain.Validators;

public sealed class HostActionPermissionMustExistValidator : IPreEventValidator
{
    public EventValidationResult Validate(object stateData, EventPayload payload)
    {
        var permissionId = payload.EventData switch
        {
            HostActionAddedV1 data => data.PermissionId,
            HostActionAddedV2 data => data.PermissionId,
            HostActionUpdatedV1 data => data.PermissionId,
            HostActionUpdatedV2 data => data.PermissionId,
            _ => throw new InvalidCastException()
        };
        var exists = ((ProjectStateData)stateData).Permissions.ContainsKey(permissionId);

        return EventValidationResult.FromPayload(
            payload,
            nameof(HostActionPermissionMustExistValidator),
            exists,
            exists ? null : $"Project permission '{permissionId.Value}' does not exist."
        );
    }
}
