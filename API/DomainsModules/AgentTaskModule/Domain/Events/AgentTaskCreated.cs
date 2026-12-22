using EventSourcing.Shared.Interfaces;
using EventSourcing.Shared.Models;
using IdentityModule.Shared;
using ProjectModule.Shared;
using AgentTaskModule.Shared;

namespace AgentTaskModule.Domain.Events;

public interface IAgentTaskCreated : IEvent;

/// <summary>Starts an assignment: the root task is the coordinator's session and has the stream's ID.</summary>
public sealed record AgentTaskCreatedV1(SandboxId SandboxId, UserId AgentId, Guid ThreadId) : IAgentTaskCreated
{
    public object Apply(object stateData, EventExecutionInfo eventExecutionInfo)
    {
        var assignment = (AgentTaskStateData)stateData;
        assignment.SandboxId = SandboxId;
        assignment.Root.Id = new AgentTaskId(eventExecutionInfo.AggregateId.Value);
        assignment.Root.AgentId = AgentId;
        assignment.Root.ThreadId = ThreadId;
        return assignment;
    }
}
