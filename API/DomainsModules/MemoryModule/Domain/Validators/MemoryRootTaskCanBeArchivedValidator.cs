using EventSourcing.Shared.Models;
using MemoryModule.Domain.Events;
using Shared.Interfaces;

namespace MemoryModule.Domain.Validators;

public sealed class MemoryRootTaskCanBeArchivedValidator : IPreEventValidator
{
    public EventValidationResult Validate(object stateData, EventPayload payload)
    {
        var memory = (MemoryStateData)stateData;
        var archive = (MemoryRootTaskArchivedV1)payload.EventData;
        var valid = memory.TaskId == archive.TaskId && memory.RootTaskId == archive.TaskId;
        return EventValidationResult.FromPayload(payload, nameof(MemoryRootTaskCanBeArchivedValidator), valid,
            valid ? null : "Only the session's own root assignment can be archived.");
    }
}
