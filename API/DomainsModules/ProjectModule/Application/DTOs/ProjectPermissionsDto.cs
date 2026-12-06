using ProjectModule.Domain;

namespace ProjectModule.Application.DTOs;

public sealed record ProjectPermissionDto(Guid Id, string Key);

public sealed record ProjectUserPermissionsDto(Guid UserId, List<Guid> PermissionIds);

public sealed record ProjectPermissionsDto(
    List<ProjectPermissionDto> Permissions,
    List<ProjectUserPermissionsDto> Users
)
{
    public static ProjectPermissionsDto FromStateData(ProjectStateData project) =>
        new(
            project.Permissions
                .Select(permission => new ProjectPermissionDto(permission.Key.Value, permission.Value))
                .OrderBy(permission => permission.Key, StringComparer.OrdinalIgnoreCase)
                .ToList(),
            project.UserPermissions
                .Select(user => new ProjectUserPermissionsDto(
                    user.Key.Value,
                    user.Value.Select(permissionId => permissionId.Value).Order().ToList()
                ))
                .OrderBy(user => user.UserId)
                .ToList()
        );
}
