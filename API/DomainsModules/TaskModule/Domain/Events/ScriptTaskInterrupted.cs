using EventSourcing.Shared.Interfaces;
using EventSourcing.Shared.Models;
using TaskModule.Shared;

namespace TaskModule.Domain.Events;

public interface IScriptTaskInterrupted : IEvent;

/// <summary>The runner stopped or restarted while the script was running.</summary>
public sealed record ScriptTaskInterruptedV1(TaskId TaskId, string Output) : IScriptTaskInterrupted
{
    public object Apply(object stateData, EventExecutionInfo eventExecutionInfo)
    {
        var taskStateData = (TaskStateData)stateData;
        var script = taskStateData.Scripts[TaskId];
        script.Status = ScriptTaskStatus.Interrupted;
        script.Output = Output;
        return taskStateData;
    }
}
