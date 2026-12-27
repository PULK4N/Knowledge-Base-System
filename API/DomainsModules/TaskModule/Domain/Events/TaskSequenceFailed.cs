using EventSourcing.Shared.Interfaces;
using EventSourcing.Shared.Models;

namespace TaskModule.Domain.Events;

public interface ITaskSequenceFailed : IEvent;

public sealed record TaskSequenceFailedV1 : ITaskSequenceFailed
{
    public object Apply(object stateData, EventExecutionInfo eventExecutionInfo)
    {
        var taskStateData = (TaskStateData)stateData;
        taskStateData.Status = TaskRunStatus.Failed;
        return taskStateData;
    }
}
