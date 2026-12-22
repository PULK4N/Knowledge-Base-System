using ProjectModule.Shared;

namespace SandboxModule.Application.DTOs;

/// <summary>A sandbox the runner keeps a container for.</summary>
public sealed record RunnerSandboxDto(
    Guid ProjectId,
    string ProjectName,
    Guid SandboxId,
    Guid AgentId,
    AgentCli AgentCli,
    List<Guid> AgentIds,
    string RepositoryPath
);
