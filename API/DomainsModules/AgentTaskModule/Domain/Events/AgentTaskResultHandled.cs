using EventSourcing.Shared.Interfaces;
using EventSourcing.Shared.Models;
using AgentTaskModule.Shared;

namespace AgentTaskModule.Domain.Events;

public interface IAgentTaskResultHandled : IEvent;

/// <summary>The parent's session received this child's result as a prompt.</summary>
public sealed record AgentTaskResultHandledV1(AgentTaskId TaskId) : IAgentTaskResultHandled
{
    public object Apply(object stateData, EventExecutionInfo eventExecutionInfo)
    {
        var assignment = (AgentTaskStateData)stateData;
        assignment.Find(TaskId)!.IsResultHandledByParent = true;
        return assignment;
    }
}
