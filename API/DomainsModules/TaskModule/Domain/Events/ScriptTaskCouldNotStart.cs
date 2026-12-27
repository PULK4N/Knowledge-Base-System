using EventSourcing.Shared.Interfaces;
using EventSourcing.Shared.Models;
using TaskModule.Shared;

namespace TaskModule.Domain.Events;

public interface IScriptTaskCouldNotStart : IEvent;

/// <summary>The host lacks the folder or the shell; <see cref="Output"/> says which.</summary>
public sealed record ScriptTaskCouldNotStartV1(TaskId TaskId, string Output) : IScriptTaskCouldNotStart
{
    public object Apply(object stateData, EventExecutionInfo eventExecutionInfo)
    {
        var taskStateData = (TaskStateData)stateData;
        var script = taskStateData.Scripts[TaskId];
        script.Status = ScriptTaskStatus.CouldNotStart;
        script.Output = Output;
        return taskStateData;
    }
}
