using EventSourcing.Shared.Interfaces;
using EventSourcing.Shared.Models;
using IdentityModule.Shared;
using MemoryModule.Domain.Models;
using ProjectModule.Shared;

namespace MemoryModule.Domain.Events;

public interface ISandboxSessionStarted : IEvent;

/// <summary>
/// The user started the session from the KB. Written before the first prompt is sent, so the session can be
/// opened at once and the agent's first hook finds it instead of creating one.
/// </summary>
public sealed record SandboxSessionStartedV1(
    ThreadId ThreadId, ProjectId ProjectId, SandboxId SandboxId, UserId AgentId) : ISandboxSessionStarted
{
    public object Apply(object stateData, EventExecutionInfo eventExecutionInfo)
    {
        var memory = (MemoryStateData)stateData;
        memory.ThreadId = ThreadId;
        memory.ProjectId = ProjectId;
        memory.SandboxId = SandboxId;
        memory.AgentId = AgentId;
        return memory;
    }
}
