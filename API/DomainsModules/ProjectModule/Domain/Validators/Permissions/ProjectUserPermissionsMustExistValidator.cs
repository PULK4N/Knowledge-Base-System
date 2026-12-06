using EventSourcing.Shared.Models;
using ProjectModule.Domain.Events;
using Shared.Interfaces;

namespace ProjectModule.Domain.Validators;

public sealed class ProjectUserPermissionsMustExistValidator : IPreEventValidator
{
    public EventValidationResult Validate(object stateData, EventPayload payload)
    {
        var permissionIds = payload.EventData switch
        {
            ProjectUserPermissionsSetV1 data => data.PermissionIds,
            _ => throw new InvalidCastException()
        };
        var defined = ((ProjectStateData)stateData).Permissions;
        var unknown = permissionIds.Where(permissionId => !defined.ContainsKey(permissionId)).ToList();

        return EventValidationResult.FromPayload(
            payload,
            nameof(ProjectUserPermissionsMustExistValidator),
            unknown.Count == 0,
            unknown.Count == 0
                ? null
                : $"Unknown project permissions: {string.Join(", ", unknown.Select(permissionId => permissionId.Value))}."
        );
    }
}
