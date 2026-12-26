using System.Collections.Immutable;
using EventSourcing.Shared.Interfaces;
using EventSourcing.Shared.Models;
using TaskModule.Shared;

namespace TaskModule.Domain.Events;

public interface IAgentTasksSpawned : IEvent;

public sealed record AgentTasksSpawnedV1(TaskId ParentId, ImmutableArray<SpawnedAgentTask> Tasks) : IAgentTasksSpawned
{
    public object Apply(object stateData, EventExecutionInfo eventExecutionInfo)
    {
        var taskStateData = (TaskStateData)stateData;
        var parent = taskStateData.Agents[ParentId];
        foreach (var spawnedAgentTask in Tasks)
        {
            taskStateData.Agents.Add(spawnedAgentTask.Id, new AgentTask
            {
                Id = spawnedAgentTask.Id,
                ParentId = ParentId,
                AgentId = spawnedAgentTask.AgentId,
                SandboxId = parent.SandboxId,
                Attempts = [new AgentAttempt { Prompt = spawnedAgentTask.Prompt }]
            });
            parent.Children.Add(spawnedAgentTask.Id);
        }
        return taskStateData;
    }
}
