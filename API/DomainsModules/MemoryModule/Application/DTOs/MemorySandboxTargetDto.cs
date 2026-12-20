using ProjectModule.Shared;

namespace MemoryModule.Application.DTOs;

/// <summary>The sandbox a session ran in, with its project: the only place a reply to the session goes.</summary>
public sealed record MemorySandboxTargetDto(Guid ProjectId, string ProjectName, MemorySandboxDto Sandbox)
{
    public static MemorySandboxTargetDto FromTarget(SandboxTarget target) =>
        new(
            target.ProjectId.Value,
            target.ProjectName,
            new MemorySandboxDto(target.SandboxId.Value, target.AgentId, target.AgentCli, target.RepositoryPath)
        );
}

public sealed record MemorySandboxDto(Guid Id, Guid AgentId, AgentCli AgentCli, string RepositoryPath);
