using EventSourcing.Shared.Interfaces;
using EventSourcing.Shared.Models;
using AgentTaskModule.Shared;

namespace AgentTaskModule.Domain.Events;

public interface IAgentTaskThreadBound : IEvent;

public sealed record AgentTaskThreadBoundV1(AgentTaskId TaskId, Guid ThreadId) : IAgentTaskThreadBound
{
    public object Apply(object stateData, EventExecutionInfo eventExecutionInfo)
    {
        var assignment = (AgentTaskStateData)stateData;
        assignment.Find(TaskId)!.ThreadId = ThreadId;
        return assignment;
    }
}
