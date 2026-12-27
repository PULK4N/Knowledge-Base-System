using EventSourcing.Shared.Interfaces;
using EventSourcing.Shared.Models;
using TaskModule.Shared;

namespace TaskModule.Domain.Events;

public interface IScriptTaskFailed : IEvent;

public sealed record ScriptTaskFailedV1(TaskId TaskId, int ExitCode, string Output) : IScriptTaskFailed
{
    public object Apply(object stateData, EventExecutionInfo eventExecutionInfo)
    {
        var taskStateData = (TaskStateData)stateData;
        var script = taskStateData.Scripts[TaskId];
        script.Status = ScriptTaskStatus.Failed;
        script.ExitCode = ExitCode;
        script.Output = Output;
        return taskStateData;
    }
}
