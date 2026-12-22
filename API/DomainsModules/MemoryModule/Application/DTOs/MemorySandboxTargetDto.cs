using ProjectModule.Domain;
using ProjectModule.Domain.Models;
using ProjectModule.Shared;

namespace MemoryModule.Application.DTOs;

/// <summary>The sandbox a session ran in, with its project: the only place a reply to the session goes.</summary>
public sealed record MemorySandboxTargetDto(Guid ProjectId, string ProjectName, MemorySandboxDto Sandbox)
{
    public static MemorySandboxTargetDto FromProject(ProjectStateData project, Sandbox sandbox) =>
        new(
            project.Id.Value,
            project.ProjectName,
            new MemorySandboxDto(sandbox.Id.Value, (project.SandboxConfiguration?.CoordinatorAgentId ?? sandbox.AgentId).Value, sandbox.AgentCli, sandbox.RepositoryPath)
        );
}

public sealed record MemorySandboxDto(Guid Id, Guid AgentId, AgentCli AgentCli, string RepositoryPath);
