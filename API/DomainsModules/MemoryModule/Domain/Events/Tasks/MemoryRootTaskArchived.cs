using AgentTaskModule.Shared;
using EventSourcing.Shared.Interfaces;
using EventSourcing.Shared.Models;

namespace MemoryModule.Domain.Events;

public interface IMemoryRootTaskArchived : IEvent;

/// <summary>The coordinator's assignment finished; the session is free for the next one.</summary>
public sealed record MemoryRootTaskArchivedV1(AgentTaskId TaskId) : IMemoryRootTaskArchived
{
    public object Apply(object stateData, EventExecutionInfo eventExecutionInfo)
    {
        var memory = (MemoryStateData)stateData;
        memory.TaskId = null;
        memory.RootTaskId = null;
        return memory;
    }
}
