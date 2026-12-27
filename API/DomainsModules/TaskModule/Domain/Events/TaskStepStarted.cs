using EventSourcing.Shared.Interfaces;
using EventSourcing.Shared.Models;

namespace TaskModule.Domain.Events;

public interface ITaskStepStarted : IEvent;

public sealed record TaskStepStartedV1(int StepNumber) : ITaskStepStarted
{
    public object Apply(object stateData, EventExecutionInfo eventExecutionInfo)
    {
        var taskStateData = (TaskStateData)stateData;
        taskStateData.CurrentStepNumber = StepNumber;
        taskStateData.Status = TaskRunStatus.Running;
        return taskStateData;
    }
}
