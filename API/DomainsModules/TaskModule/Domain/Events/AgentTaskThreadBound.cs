using EventSourcing.Shared.Interfaces;
using EventSourcing.Shared.Models;
using TaskModule.Shared;

namespace TaskModule.Domain.Events;

public interface IAgentTaskThreadBound : IEvent;

public sealed record AgentTaskThreadBoundV1(TaskId TaskId, Guid ThreadId) : IAgentTaskThreadBound
{
    public object Apply(object stateData, EventExecutionInfo eventExecutionInfo)
    {
        var taskStateData = (TaskStateData)stateData;
        taskStateData.Agents[TaskId].CurrentAttempt.ThreadId = ThreadId;
        return taskStateData;
    }
}
