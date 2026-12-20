using EventSourcing.Shared.Interfaces;
using EventSourcing.Shared.Models;
using AgentTaskModule.Shared;

namespace AgentTaskModule.Domain.Events;

public interface IAgentTaskNoteAdded : IEvent;

public sealed record AgentTaskNoteAddedV1(AgentTaskId TaskId, string Content) : IAgentTaskNoteAdded
{
    public object Apply(object stateData, EventExecutionInfo eventExecutionInfo)
    {
        var assignment = (AgentTaskStateData)stateData;
        assignment.Find(TaskId)!.Notes.Add(new AgentTaskNote(eventExecutionInfo.Timestamp, Content));
        return assignment;
    }
}
