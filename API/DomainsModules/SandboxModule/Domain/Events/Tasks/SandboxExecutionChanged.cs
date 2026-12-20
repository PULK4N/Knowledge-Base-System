using EventSourcing.Shared.Interfaces;
using EventSourcing.Shared.Models;
using SandboxModule.Shared;

namespace SandboxModule.Domain.Events;

public interface ISandboxExecutionChanged : IEvent;

public sealed record SandboxExecutionChangedV1(TaskId TaskId, Guid? ExecutionId) : ISandboxExecutionChanged
{
    public object Apply(object stateData, EventExecutionInfo eventExecutionInfo)
    {
        var runtime = (SandboxRuntimeStateData)stateData;
        if (ExecutionId is { } id)
            runtime.Executions[TaskId] = id;
        else
            runtime.Executions.Remove(TaskId);
        return runtime;
    }
}
