namespace ProjectModule.Shared;

/// <summary>Identifies a host action definition on a project.</summary>
public readonly record struct HostActionId(Guid Value)
{
    public static HostActionId FromDatabaseGuid(Guid value) =>
        new(value);
}
