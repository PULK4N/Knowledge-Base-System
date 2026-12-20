using EventSourcing.Shared.Interfaces;
using EventSourcing.Shared.Models;
using SandboxModule.Shared;

namespace SandboxModule.Domain.Events;

public interface ITaskClaimed : IEvent;

public sealed record TaskClaimedV1(int Attempt, Guid ExecutionId, Guid? ResultId) : ITaskClaimed
{
    public object Apply(object stateData, EventExecutionInfo eventExecutionInfo)
    {
        var task = (TaskStateData)stateData;
        task.Phase = TaskPhase.Running;
        task.ExecutionId = ExecutionId;
        task.ProcessingResultId = ResultId;
        return task;
    }
}
