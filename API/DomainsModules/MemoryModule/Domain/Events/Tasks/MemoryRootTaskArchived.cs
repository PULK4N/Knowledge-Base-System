using TaskModule.Shared;
using EventSourcing.Shared.Interfaces;
using EventSourcing.Shared.Models;

namespace MemoryModule.Domain.Events;

public interface IMemoryRootTaskArchived : IEvent;

/// <summary>The coordinator's assignment finished; the session is free for the next one.</summary>
public sealed record MemoryRootTaskArchivedV1(TaskId TaskId) : IMemoryRootTaskArchived
{
    public object Apply(object stateData, EventExecutionInfo eventExecutionInfo)
    {
        var memoryStateData = (MemoryStateData)stateData;
        memoryStateData.TaskId = null;
        memoryStateData.RootTaskId = null;
        return memoryStateData;
    }
}
