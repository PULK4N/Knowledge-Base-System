namespace ProjectModule.Shared;

/// <summary>Finds a sandbox by its ID alone, for callers that do not know its project.</summary>
public interface ISandboxTargets
{
    Task<SandboxTarget?> Find(SandboxId sandboxId);
}
