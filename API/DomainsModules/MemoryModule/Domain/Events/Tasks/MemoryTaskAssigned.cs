using TaskModule.Shared;
using EventSourcing.Shared.Interfaces;
using EventSourcing.Shared.Models;
using IdentityModule.Shared;
using MemoryModule.Domain.Models;
using ProjectModule.Shared;

namespace MemoryModule.Domain.Events;

public interface IMemoryTaskAssigned : IEvent;

/// <summary>Can arrive before the session's first hook, so it also sets the thread, sandbox and agent.</summary>
public sealed record MemoryTaskAssignedV1(
    ThreadId ThreadId, ProjectId ProjectId, SandboxId SandboxId, UserId AgentId, TaskId TaskId, TaskId RootTaskId
) : IMemoryTaskAssigned
{
    public object Apply(object stateData, EventExecutionInfo eventExecutionInfo)
    {
        var memoryStateData = (MemoryStateData)stateData;
        memoryStateData.ThreadId = ThreadId;
        memoryStateData.ProjectId = ProjectId;
        memoryStateData.SandboxId = SandboxId;
        memoryStateData.AgentId = AgentId;
        memoryStateData.TaskId = TaskId;
        memoryStateData.RootTaskId = RootTaskId;
        memoryStateData.RootTaskAssignments[RootTaskId] = eventExecutionInfo.Timestamp;
        return memoryStateData;
    }
}
