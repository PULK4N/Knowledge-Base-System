using EventSourcing.Shared.Interfaces;
using EventSourcing.Shared.Models;
using MemoryModule.Domain.Models;
using ProjectModule.Shared;
using SandboxModule.Shared;

namespace MemoryModule.Domain.Events;

public interface IMemoryTaskAssigned : IEvent;

public sealed record MemoryTaskAssignedV1(ThreadId ThreadId, ProjectId ProjectId, SandboxId SandboxId, TaskId TaskId, TaskId RootTaskId) : IMemoryTaskAssigned
{
    public object Apply(object stateData, EventExecutionInfo eventExecutionInfo)
    {
        var memory = (MemoryStateData)stateData;
        memory.ThreadId = ThreadId;
        memory.ProjectId = ProjectId;
        memory.SandboxId = SandboxId;
        memory.TaskAssignmentTimes[RootTaskId] = eventExecutionInfo.Timestamp;
        memory.TaskId = TaskId;
        memory.RootTaskId = RootTaskId;
        return memory;
    }
}
