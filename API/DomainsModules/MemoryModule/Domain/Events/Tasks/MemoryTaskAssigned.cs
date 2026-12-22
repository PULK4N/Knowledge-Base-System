using AgentTaskModule.Shared;
using EventSourcing.Shared.Interfaces;
using EventSourcing.Shared.Models;
using IdentityModule.Shared;
using MemoryModule.Domain.Models;
using ProjectModule.Shared;

namespace MemoryModule.Domain.Events;

public interface IMemoryTaskAssigned : IEvent;

/// <summary>Can arrive before the session's first hook, so it also sets the thread, sandbox and agent.</summary>
public sealed record MemoryTaskAssignedV1(
    ThreadId ThreadId, ProjectId ProjectId, SandboxId SandboxId, UserId AgentId, AgentTaskId TaskId, AgentTaskId RootTaskId
) : IMemoryTaskAssigned
{
    public object Apply(object stateData, EventExecutionInfo eventExecutionInfo)
    {
        var memory = (MemoryStateData)stateData;
        memory.ThreadId = ThreadId;
        memory.ProjectId = ProjectId;
        memory.SandboxId = SandboxId;
        memory.AgentId = AgentId;
        memory.TaskId = TaskId;
        memory.RootTaskId = RootTaskId;
        memory.RootTaskAssignments[RootTaskId] = eventExecutionInfo.Timestamp;
        return memory;
    }
}
