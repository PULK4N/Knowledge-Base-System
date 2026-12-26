using TaskModule.Domain;
using TaskModule.Shared;
using EventSourcing.Core;
using EventSourcing.Shared.Models;
using IdentityModule.Domain;
using IdentityModule.Shared;
using MemoryModule.Domain;
using MemoryModule.Domain.Models;
using ProjectModule.Domain;
using ProjectModule.Shared;

namespace TaskModule.Application;

/// <summary>Reads task state and related aggregates by ID.</summary>
public sealed class TaskReader(StateMachineHandler handler)
{
    public async Task<TaskStateData> GetTaskStateData(TaskId rootTaskId) =>
        (await handler.GetByAggregateId(AggregateId.FromDatabaseGuid(rootTaskId.Value)))?.StateData as TaskStateData
        ?? throw new InvalidOperationException("Unknown assignment.");

    public async Task<MemoryStateData?> Session(Guid threadId)
    {
        var sessionAggregateMapStateData = (await handler.GetByAggregateId(MemoryAggregateIds.SessionAggregateMap))?.StateData
            as SessionAggregateMapStateData;
        if (sessionAggregateMapStateData is null ||
            !sessionAggregateMapStateData.AggregateIdsBySession.TryGetValue(new ThreadId(threadId), out var memoryId))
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
