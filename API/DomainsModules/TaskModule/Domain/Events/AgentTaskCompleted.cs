using EventSourcing.Shared.Interfaces;
using EventSourcing.Shared.Models;
using TaskModule.Shared;

namespace TaskModule.Domain.Events;

public interface IAgentTaskCompleted : IEvent;

public sealed record AgentTaskCompletedV1(TaskId TaskId, string Response) : IAgentTaskCompleted
{
    public object Apply(object stateData, EventExecutionInfo eventExecutionInfo)
    {
        var taskStateData = (TaskStateData)stateData;
        var attempt = taskStateData.Agents[TaskId].CurrentAttempt;
        attempt.IsCompleted = true;
        attempt.Response = Response;
        if (TaskId.Value == taskStateData.Id.Value)
            taskStateData.Status = TaskRunStatus.Completed;
        return taskStateData;
    }
}
