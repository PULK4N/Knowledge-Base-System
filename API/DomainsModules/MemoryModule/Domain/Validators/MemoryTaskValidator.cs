using EventSourcing.Shared.Models;
using MemoryModule.Domain.Events;
using SandboxModule.Shared;
using Shared.Interfaces;

namespace MemoryModule.Domain.Validators;

public sealed class MemoryTaskValidator : IPreEventValidator
{
    public EventValidationResult Validate(object stateData, EventPayload payload)
    {
        var memory = (MemoryStateData)stateData;
        var valid = !memory.IsDeleted && (payload.EventData switch
        {
            MemoryTaskAssignedV1 assignment => memory.TaskId is null && memory.RootTaskId is null &&
                assignment.ThreadId.Value != Guid.Empty && (memory.ThreadId == default || memory.ThreadId == assignment.ThreadId) &&
                assignment.ProjectId.Value != Guid.Empty && (memory.ProjectId is null || memory.ProjectId == assignment.ProjectId) &&
                assignment.SandboxId.Value != Guid.Empty && (memory.SandboxId is null || memory.SandboxId == assignment.SandboxId) &&
                assignment.TaskId.Value != Guid.Empty && assignment.RootTaskId.Value != Guid.Empty &&
                (memory.ArchivedRootTaskIds.Count == 0 ||
                    (assignment.TaskId == assignment.RootTaskId && !memory.ArchivedRootTaskIds.Contains(assignment.TaskId))),
            MemoryRootTaskArchivedV1 archive => memory.TaskId == archive.TaskId && memory.RootTaskId == archive.TaskId &&
                archive.Phase is TaskPhase.Completed or TaskPhase.Failed,
            _ => false
        });
        return EventValidationResult.FromPayload(payload, nameof(MemoryTaskValidator), valid,
            valid ? null : "A session can only release a terminal root assignment.");
    }
}
