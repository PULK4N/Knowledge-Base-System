using EventSourcing.Shared.Interfaces;
using EventSourcing.Shared.Models;
using IdentityModule.Shared;
using ProjectModule.Shared;
using TaskModule.Shared;

namespace TaskModule.Domain.Events;

public interface IAgentTaskCreated : IEvent;

/// <summary>Starts an assignment: the root task is the coordinator's session and has the stream's ID.</summary>
public sealed record AgentTaskCreatedV1(SandboxId SandboxId, UserId AgentId, Guid ThreadId) : IAgentTaskCreated
{
    public object Apply(object stateData, EventExecutionInfo eventExecutionInfo)
    {
        var taskStateData = (TaskStateData)stateData;
        var coordinatorId = new TaskId(eventExecutionInfo.AggregateId.Value);
        taskStateData.Status = TaskRunStatus.Running;
        taskStateData.Steps.Add(new TaskStep { AgentIds = [coordinatorId] });
        taskStateData.Agents.Add(coordinatorId, new AgentTask
        {
            Id = coordinatorId,
            AgentId = AgentId,
            SandboxId = SandboxId,
            Attempts = [new AgentAttempt { ThreadId = ThreadId }]
        });
        return taskStateData;
    }
}
