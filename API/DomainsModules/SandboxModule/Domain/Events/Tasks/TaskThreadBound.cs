using EventSourcing.Shared.Interfaces;
using EventSourcing.Shared.Models;

namespace SandboxModule.Domain.Events;

public interface ITaskThreadBound : IEvent;

public sealed record TaskThreadBoundV1(Guid ExecutionId, Guid ThreadId) : ITaskThreadBound
{
    public object Apply(object stateData, EventExecutionInfo eventExecutionInfo)
    {
        var task = (TaskStateData)stateData;
        task.ThreadId = ThreadId;
        return task;
    }
}
