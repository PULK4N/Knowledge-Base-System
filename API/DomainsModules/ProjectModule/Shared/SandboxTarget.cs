namespace ProjectModule.Shared;

/// <summary>A sandbox with the project that holds it: where a message to that sandbox goes.</summary>
public sealed record SandboxTarget(
    ProjectId ProjectId,
    string ProjectName,
    SandboxId SandboxId,
    Guid AgentId,
    AgentCli AgentCli,
    string RepositoryPath
);
