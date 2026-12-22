using EventSourcing.Shared.Interfaces;
using EventSourcing.Shared.Models;
using IdentityModule.Shared;
using ProjectModule.Shared;

namespace MemoryModule.Domain.Events;

public interface IMemorySandboxAssigned : IEvent;

/// <summary>
/// The project is stored with the sandbox so readers load that one project instead of searching.
/// The first hook is sent with the sandbox agent's own key, so its executor is the agent that owns the session.
/// </summary>
public sealed record MemorySandboxAssignedV1(ProjectId ProjectId, SandboxId SandboxId) : IMemorySandboxAssigned
{
    public object Apply(object stateData, EventExecutionInfo eventExecutionInfo)
    {
        var memory = (MemoryStateData)stateData;
        memory.ProjectId = ProjectId;
        memory.SandboxId = SandboxId;
        memory.AgentId = new UserId(eventExecutionInfo.EventExecutor.Value);
        return memory;
    }
}
