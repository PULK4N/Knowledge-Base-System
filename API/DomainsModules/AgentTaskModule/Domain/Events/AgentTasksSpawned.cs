using System.Collections.Immutable;
using EventSourcing.Shared.Interfaces;
using EventSourcing.Shared.Models;
using AgentTaskModule.Shared;

namespace AgentTaskModule.Domain.Events;

public interface IAgentTasksSpawned : IEvent;

public sealed record AgentTasksSpawnedV1(AgentTaskId ParentId, ImmutableArray<SpawnedAgentTask> Tasks) : IAgentTasksSpawned
{
    public object Apply(object stateData, EventExecutionInfo eventExecutionInfo)
    {
        var assignment = (AgentTaskStateData)stateData;
        var parent = assignment.Find(ParentId)!;
        foreach (var spawned in Tasks)
            parent.Children.Add(spawned.Id, new AgentTask { Id = spawned.Id, ParentId = ParentId, AgentId = spawned.AgentId });
        return assignment;
    }
}
