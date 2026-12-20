using EventSourcing.Shared.Interfaces;
using EventSourcing.Shared.Models;

namespace SandboxModule.Domain.Events;

public interface ITaskNoteAdded : IEvent;

public sealed record TaskNoteAddedV1(string Content) : ITaskNoteAdded
{
    public object Apply(object stateData, EventExecutionInfo eventExecutionInfo)
    {
        var task = (TaskStateData)stateData;
        task.Notes.Add(new TaskNote(eventExecutionInfo.Timestamp, Content));
        return task;
    }
}
