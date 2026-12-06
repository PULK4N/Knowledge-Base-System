namespace ProjectModule.Shared;

/// <summary>
/// Identifies a project permission in code; the UI shows its key instead. Shared because agent
/// accounts keep the same grants as the project.
/// </summary>
public readonly record struct ProjectPermissionId(Guid Value)
{
    public static ProjectPermissionId FromDatabaseGuid(Guid value) =>
        new(value);
}
