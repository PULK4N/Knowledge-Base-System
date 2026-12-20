using AgentTaskModule.Domain;
using AgentTaskModule.Shared;
using EventSourcing.Core;
using EventSourcing.Shared.Models;
using IdentityModule.Domain;
using IdentityModule.Shared;
using MemoryModule.Domain;
using MemoryModule.Domain.Models;
using ProjectModule.Domain;
using ProjectModule.Shared;

namespace AgentTaskModule.Application;

/// <summary>Reads the aggregates agent tasks depend on, by ID.</summary>
public sealed class AgentTaskReader(StateMachineHandler handler)
{
    public async Task<AgentTaskStateData> Assignment(AgentTaskId rootTaskId) =>
        (await handler.GetByAggregateId(AggregateId.FromDatabaseGuid(rootTaskId.Value)))?.StateData as AgentTaskStateData
        ?? throw new InvalidOperationException("Unknown assignment.");

    public async Task<MemoryStateData?> Session(Guid threadId)
    {
        var map = (await handler.GetByAggregateId(MemoryAggregateIds.SessionAggregateMap))?.StateData
            as SessionAggregateMapStateData;
        if (map is null || !map.AggregateIdsBySession.TryGetValue(new ThreadId(threadId), out var memoryId))
            return null;
        return await Session(memoryId);
    }

    public async Task<MemoryStateData?> Session(AggregateId memoryId) =>
        (await handler.GetByAggregateId(memoryId))?.StateData as MemoryStateData;

    public async Task<AccountStateData?> Agent(UserId agentId) =>
        (await handler.GetByAggregateId(AggregateId.FromDatabaseGuid(agentId.Value)))?.StateData
            is AccountStateData { IsCreated: true, IsAgent: true, IsDeleted: false } agent ? agent : null;

    public async Task<ProjectStateData?> Project(ProjectId projectId) =>
        (await handler.GetByAggregateId(AggregateId.FromDatabaseGuid(projectId.Value)))?.StateData
            is ProjectStateData { IsDeleted: false } project ? project : null;
}
