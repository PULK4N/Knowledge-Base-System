using ProjectModule.Shared;
using ActionModule.Shared.Models;
using EventSourcing.Core;
using EventSourcing.Shared.Models;
using ProjectModule.Domain;
using SharedModule.Constants;

namespace SandboxModule.Application;

/// <summary>Reads the project aggregate that holds the host actions and sandboxes.</summary>
public sealed class SandboxProjects(StateMachineHandler stateMachineHandler) : ISandboxSessionValidator
{
    public async Task<bool> IsCurrent(SandboxSession session, Guid accountId)
    {
        var project = await Get(session.ProjectId.Value);
        return project is not null
            && project.Sandboxes.TryGetValue(session.SandboxId, out var sandbox)
            && (project.SandboxConfiguration?.CoordinatorAgentId ?? sandbox.AgentId).Value == accountId;
    }

    public async Task<ProjectStateData?> Get(Guid projectId) =>
        (await stateMachineHandler.GetByAggregateId(AggregateId.FromDatabaseGuid(projectId)))?.StateData
            is ProjectStateData { IsDeleted: false } project
            ? project
            : null;

    /// <summary>
    /// The repository a request works in. A managed sandbox key names its sandbox, so the
    /// sandbox's host folder replaces whatever path the container sent (its <c>/workspace</c>).
    /// </summary>
    public async Task<string> RepositoryPathOf(Executor executor, string requested)
    {
        if (executor.SandboxSession is not { } session)
            return requested;

        var project = await Get(session.ProjectId.Value);
        return project is not null && project.Sandboxes.TryGetValue(session.SandboxId, out var sandbox)
            ? sandbox.RepositoryPath
            : throw new UnauthorizedAccessException("The key's sandbox no longer exists.");
    }

    /// <summary>The project a repository path is linked to, by the exact path the hooks send.</summary>
    public async Task<ProjectStateData?> GetByRepositoryPath(string repositoryPath)
    {
        var map = (await stateMachineHandler.GetByAggregateId(
            AggregateId.FromDatabaseGuid(StateDataAggregateIds.RepositoryToProjectMap)))?.StateData
            as RepositoryToProjectMapStateData;

        return map is not null && map.RepositoryToProjectMap.TryGetValue(repositoryPath, out var projectId)
            ? await Get(projectId.Value)
            : null;
    }
}
