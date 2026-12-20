using EventSourcing.Shared.Interfaces;
using EventSourcing.Shared.Models;
using SandboxModule.Shared;

namespace MemoryModule.Domain.Events;

public interface IMemoryRootTaskArchived : IEvent;

public sealed record MemoryRootTaskArchivedV1(TaskId TaskId, TaskPhase Phase) : IMemoryRootTaskArchived
{
    public object Apply(object stateData, EventExecutionInfo eventExecutionInfo)
    {
        var memory = (MemoryStateData)stateData;
        memory.ArchivedRootTaskIds.Add(TaskId);
        memory.TaskId = null;
        memory.RootTaskId = null;
        return memory;
    }
}
