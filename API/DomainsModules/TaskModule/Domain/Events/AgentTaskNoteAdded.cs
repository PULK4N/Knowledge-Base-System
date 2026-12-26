using EventSourcing.Shared.Interfaces;
using EventSourcing.Shared.Models;
using TaskModule.Shared;

namespace TaskModule.Domain.Events;

public interface IAgentTaskNoteAdded : IEvent;

public sealed record AgentTaskNoteAddedV1(TaskId TaskId, string Content) : IAgentTaskNoteAdded
{
    public object Apply(object stateData, EventExecutionInfo eventExecutionInfo)
    {
        var taskStateData = (TaskStateData)stateData;
        taskStateData.Agents[TaskId].Notes.Add(new AgentTaskNote(eventExecutionInfo.Timestamp, Content));
        return taskStateData;
    }
}
