using EventSourcing.Shared.Interfaces;
using EventSourcing.Shared.Models;
using TaskModule.Shared;

namespace TaskModule.Domain.Events;

public interface IAgentTaskResultHandled : IEvent;

/// <summary>The parent's session received this child's result as a prompt.</summary>
public sealed record AgentTaskResultHandledV1(TaskId TaskId) : IAgentTaskResultHandled
{
    public object Apply(object stateData, EventExecutionInfo eventExecutionInfo)
    {
        var taskStateData = (TaskStateData)stateData;
        taskStateData.Agents[TaskId].CurrentAttempt.IsResultHandledByParent = true;
        return taskStateData;
    }
}
