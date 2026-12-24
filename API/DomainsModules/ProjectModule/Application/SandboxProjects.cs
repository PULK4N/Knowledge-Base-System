using ProjectModule.Shared;
using IdentityModule.Application;
using IdentityModule.Shared;
using MemoryModule.Domain;
using MemoryModule.Domain.Models;
using ActionModule.Shared.Models;
using EventSourcing.Core;
using EventSourcing.Shared.Models;
using ProjectModule.Domain;
using ProjectModule.Application.DTOs;
using IdentityModule.Domain;
using SharedModule.Constants;

namespace ProjectModule.Application;

/// <summary>Reads the project aggregate that holds the host actions and sandboxes.</summary>
public sealed class SandboxProjects(StateMachineHandler stateMachineHandler) : ISandboxSessionValidator
{
    public async Task<bool> IsCurrent(SandboxSession session, Guid accountId)
    {
        var project = await Get(session.ProjectId.Value);
        if (project is null || !project.Sandboxes.TryGetValue(session.SandboxId, out var sandbox))
            return false;
        if (project.SandboxConfiguration is not { } config)
            return sandbox.AgentId.Value == accountId;
        return (await Members(session)).Contains(new UserId(accountId));
    }

    /// <summary>The session recorded for a Codex thread, which names the sandbox agent that owns it.</summary>
    public async Task<MemoryStateData?> Session(Guid threadId)
    {
        var map = (await stateMachineHandler.GetByAggregateId(MemoryModule.Domain.MemoryAggregateIds.SessionAggregateMap))?.StateData
            as SessionAggregateMapStateData;
        return map is not null && map.AggregateIdsBySession.TryGetValue(new ThreadId(threadId), out var memoryId)
            ? (await stateMachineHandler.GetByAggregateId(memoryId))?.StateData as MemoryStateData
            : null;
    }

    public async Task<ProjectStateData> WithSandbox(Guid projectId, Guid sandboxId)
    {
        var project = await Get(projectId)
            ?? throw new InvalidOperationException($"Project '{projectId}' does not exist.");
        return project.Sandboxes.ContainsKey(new SandboxId(sandboxId))
            ? project
            : throw new InvalidOperationException($"The project has no sandbox '{sandboxId}'.");
    }

    /// <summary>The session of a thread that an agent of this sandbox owns; its agent is always set.</summary>
    public async Task<MemoryStateData> SessionIn(SandboxId sandboxId, Guid threadId)
    {
        var session = await Session(threadId);
        if (session is not { AgentId: not null })
            throw new InvalidOperationException("The session has no sandbox agent to reply to.");
        return session.SandboxId is { } owner && owner != sandboxId
            ? throw new InvalidOperationException("The session belongs to another sandbox.")
            : session;
    }

    public async Task<bool> HasSandbox(SandboxSession session) =>
        (await Get(session.ProjectId.Value))?.SandboxConfiguration?.Sandboxes.ContainsKey(session.SandboxId) == true;

    public async Task<HashSet<UserId>> Members(SandboxSession session)
    {
        var project = await Get(session.ProjectId.Value);
        if (project?.SandboxConfiguration is not { } config || !config.Sandboxes.ContainsKey(session.SandboxId))
            throw new InvalidOperationException("Configure this sandbox before provisioning it.");
        var graph = await AgentCoordination.Read(stateMachineHandler);
        return graph.ReachableFrom(config.CoordinatorAgentId);
    }

    /// <summary>The model and reasoning of each account; an account that is not an agent gets empty values.</summary>
    public async Task<Dictionary<Guid, AgentModelDto>> AgentModels(IEnumerable<UserId> accountIds)
    {
        var models = new Dictionary<Guid, AgentModelDto>();
        foreach (var accountId in accountIds)
        {
            var account = (await stateMachineHandler.GetByAggregateId(AggregateId.FromDatabaseGuid(accountId.Value)))
                ?.StateData as AccountStateData;
            models.Add(accountId.Value, new AgentModelDto(account?.Model ?? string.Empty, account?.Reasoning ?? string.Empty));
        }

        return models;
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
