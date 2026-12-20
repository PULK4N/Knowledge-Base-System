using EventSourcing.Shared.Interfaces;
using EventSourcing.Shared.Models;
using ProjectModule.Shared;

namespace MemoryModule.Domain.Events;

public interface IMemoryProjectAssigned : IEvent;

/// <summary>The project of a session outside a sandbox, found from the folder its hooks ran in.</summary>
public sealed record MemoryProjectAssignedV1(ProjectId ProjectId) : IMemoryProjectAssigned
{
    public object Apply(object stateData, EventExecutionInfo eventExecutionInfo)
    {
        var memory = (MemoryStateData)stateData;
        memory.ProjectId = ProjectId;
        return memory;
    }
}
