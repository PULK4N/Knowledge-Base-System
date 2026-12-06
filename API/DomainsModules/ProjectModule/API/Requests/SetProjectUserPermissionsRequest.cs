namespace ProjectModule.API.Requests;

public sealed record SetProjectUserPermissionsRequest(List<Guid>? PermissionIds);
