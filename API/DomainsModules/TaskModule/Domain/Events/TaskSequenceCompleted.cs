using EventSourcing.Shared.Interfaces;
using EventSourcing.Shared.Models;

namespace TaskModule.Domain.Events;

public interface ITaskSequenceCompleted : IEvent;

public sealed record TaskSequenceCompletedV1 : ITaskSequenceCompleted
{
    public object Apply(object stateData, EventExecutionInfo eventExecutionInfo)
    {
        var taskStateData = (TaskStateData)stateData;
        taskStateData.Status = TaskRunStatus.Completed;
        return taskStateData;
    }
}
