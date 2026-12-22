using EventSourcing.Shared.Interfaces;
using EventSourcing.Shared.Models;
using AgentTaskModule.Shared;

namespace AgentTaskModule.Domain.Events;

public interface IAgentTaskCompleted : IEvent;

public sealed record AgentTaskCompletedV1(AgentTaskId TaskId, string Response) : IAgentTaskCompleted
{
    public object Apply(object stateData, EventExecutionInfo eventExecutionInfo)
    {
        var assignment = (AgentTaskStateData)stateData;
        var task = assignment.Find(TaskId)!;
        task.IsCompleted = true;
        task.Response = Response;
        return assignment;
    }
}
