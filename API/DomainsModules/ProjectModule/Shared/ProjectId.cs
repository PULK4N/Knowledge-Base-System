namespace ProjectModule.Shared;

/// <summary>Identifies a project when another aggregate refers to it.</summary>
public readonly record struct ProjectId(Guid Value)
{
    public static ProjectId FromDatabaseGuid(Guid value) =>
        new(value);
}
