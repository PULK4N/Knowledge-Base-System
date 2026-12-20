using EventSourcing.Shared.Interfaces;
using EventSourcing.Shared.Models;
using ProjectModule.Shared;

namespace MemoryModule.Domain.Events;

public interface IMemorySandboxAssigned : IEvent;

public sealed record MemorySandboxAssignedV1(SandboxId SandboxId) : IMemorySandboxAssigned
{
    public object Apply(object stateData, EventExecutionInfo eventExecutionInfo)
    {
        var memory = (MemoryStateData)stateData;
        memory.SandboxId = SandboxId;
        return memory;
    }
}
