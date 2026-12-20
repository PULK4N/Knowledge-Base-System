using EventSourcing.Shared.Interfaces;
using EventSourcing.Shared.Models;
using SandboxModule.Shared;

namespace SandboxModule.Domain.Events;

public interface ITaskChildFinished : IEvent;

public sealed record TaskChildFinishedV1(TaskId ChildId, int Attempt, Guid ResultId) : ITaskChildFinished
{
    public object Apply(object stateData, EventExecutionInfo eventExecutionInfo)
    {
        var task = (TaskStateData)stateData;
        task.Outstanding.Remove(ChildId);
        task.Results.Add(ResultId, ChildId);
        return task;
    }
}
