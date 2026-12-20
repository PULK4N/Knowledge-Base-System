using EventSourcing.Shared.Interfaces;
using EventSourcing.Shared.Models;
using SandboxModule.Shared;

namespace SandboxModule.Domain.Events;

public interface ITaskReopened : IEvent;

public sealed record TaskReopenedV1(int Attempt, string Prompt) : ITaskReopened
{
    public object Apply(object stateData, EventExecutionInfo eventExecutionInfo)
    {
        var task = (TaskStateData)stateData;
        task.Attempt = Attempt;
        task.Prompt = Prompt;
        task.Phase = TaskPhase.Queued;
        return task;
    }
}
