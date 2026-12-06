namespace ProjectModule.Shared;

/// <summary>Identifies a sandbox (one agent container) on a project.</summary>
public readonly record struct SandboxId(Guid Value)
{
    public static SandboxId FromDatabaseGuid(Guid value) =>
        new(value);
}
