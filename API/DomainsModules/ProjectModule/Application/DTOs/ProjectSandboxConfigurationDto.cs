using ProjectModule.Domain;
using ProjectModule.Domain.Models;
using ProjectModule.Shared;

namespace ProjectModule.Application.DTOs;

public sealed record HostActionDto(
    Guid Id,
    string Name,
    string Description,
    string ArgsSchema,
    string LuaScript,
    Guid PermissionId,
    ActionWeight Weight,
    int TimeoutMinutes,
    int TimeoutSeconds,
    bool AutoCompact,
    bool Interrupt,
    string ToolResponse,
    string ResultMessage
)
{
    public static HostActionDto FromModel(HostAction action) =>
        new(
            action.Id.Value, action.Name, action.Description, action.ArgsSchema, action.LuaScript,
            action.PermissionId.Value, action.Weight, (int)action.Timeout.TotalMinutes, action.Timeout.Seconds,
            action.AutoCompact, action.Interrupt, action.ToolResponse, action.ResultMessage
        );
}

public sealed record SandboxDto(Guid Id, Guid AgentId, AgentCli AgentCli, string RepositoryPath)
{
    public static SandboxDto FromModel(Sandbox sandbox, Guid coordinatorId) =>
        new(sandbox.Id.Value, coordinatorId, sandbox.AgentCli, sandbox.RepositoryPath);
}

public sealed record ProjectSandboxConfigurationDto(
    Guid ProjectId,
    string ProjectName,
    Guid? CoordinatorAgentId,
    bool AutoCreateSandboxes,
    List<string> RepositoryPaths,
    List<HostActionDto> Actions,
    List<SandboxDto> Sandboxes,
    // The permissions an action can require; granting them stays with the administrator.
    List<ProjectPermissionDto> Permissions
)
{
    public static ProjectSandboxConfigurationDto FromStateData(ProjectStateData project) =>
        new(
            project.Id.Value,
            project.ProjectName,
            project.SandboxConfiguration?.CoordinatorAgentId.Value,
            project.SandboxConfiguration?.AutoCreateSandboxes ?? false,
            project.RepositoryPaths.ToList(),
            project.HostActions.Values
                .OrderBy(action => action.Name, StringComparer.Ordinal)
                .Select(HostActionDto.FromModel)
                .ToList(),
            (project.SandboxConfiguration?.Sandboxes.Values.AsEnumerable() ?? [])
                .OrderBy(sandbox => sandbox.RepositoryPath, StringComparer.Ordinal)
                .ThenBy(sandbox => sandbox.Id.Value)
                .Select(sandbox => SandboxDto.FromModel(sandbox, project.SandboxConfiguration!.CoordinatorAgentId.Value))
                .ToList(),
            project.Permissions
                .OrderBy(permission => permission.Value, StringComparer.Ordinal)
                .Select(permission => new ProjectPermissionDto(permission.Key.Value, permission.Value))
                .ToList()
        );
}
