using EventSourcing.Shared.Interfaces;
using EventSourcing.Shared.Models;
using SandboxModule.Shared;

namespace SandboxModule.Domain.Events;

public interface ITaskTurnEnded : IEvent;

public sealed record TaskTurnEndedV1(Guid ExecutionId, Guid? TurnId, TaskPhase Phase, string Response, Guid ResultId) : ITaskTurnEnded
{
    public object Apply(object stateData, EventExecutionInfo eventExecutionInfo)
    {
        var task = (TaskStateData)stateData;
        task.FinishedExecutions.Add(ExecutionId, task.Delegated);
        task.Delegated = false;
        task.ExecutionId = null;
        if (task.ProcessingResultId is { } result)
            task.Results.Remove(result);
        task.ProcessingResultId = null;
        task.Phase = Phase;
        if (task.Terminal)
            task.History.Add(new TaskOutcome(task.Attempt, task.Prompt, TurnId, Phase, Response, ResultId));
        return task;
    }
}
