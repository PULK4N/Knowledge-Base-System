using EventSourcing.Shared.Interfaces;
using EventSourcing.Shared.Models;
using TaskModule.Shared;

namespace TaskModule.Domain.Events;

public interface IAgentTaskReopened : IEvent;

/// <summary>The parent sent a follow-up to a completed child. Its earlier response stays in the event history.</summary>
public sealed record AgentTaskReopenedV1(TaskId TaskId, string Prompt) : IAgentTaskReopened
{
    public object Apply(object stateData, EventExecutionInfo eventExecutionInfo)
    {
        var taskStateData = (TaskStateData)stateData;
        var task = taskStateData.Agents[TaskId];
        task.Attempts.Add(new AgentAttempt { Prompt = Prompt, ThreadId = task.CurrentAttempt.ThreadId });
        return taskStateData;
    }
}
