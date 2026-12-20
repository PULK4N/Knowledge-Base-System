namespace ProjectModule.Shared;

/// <summary>Managed keys bind both IDs together because an agent may run in several projects.</summary>
public sealed record SandboxSession(ProjectId ProjectId, SandboxId SandboxId);
