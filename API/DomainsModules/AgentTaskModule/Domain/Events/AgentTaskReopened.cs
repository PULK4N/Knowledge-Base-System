using EventSourcing.Shared.Interfaces;
using EventSourcing.Shared.Models;
using AgentTaskModule.Shared;

namespace AgentTaskModule.Domain.Events;

public interface IAgentTaskReopened : IEvent;

/// <summary>The parent sent a follow-up to a completed child. Its earlier response stays in the event history.</summary>
public sealed record AgentTaskReopenedV1(AgentTaskId TaskId, string Prompt) : IAgentTaskReopened
{
    public object Apply(object stateData, EventExecutionInfo eventExecutionInfo)
    {
        var assignment = (AgentTaskStateData)stateData;
        var task = assignment.Find(TaskId)!;
        task.IsCompleted = false;
        task.IsResultHandledByParent = false;
        task.Response = null;
        return assignment;
    }
}
