using EventSourcing.Shared.Interfaces;
using EventSourcing.Shared.Models;
using TaskModule.Shared;

namespace TaskModule.Domain.Events;

public interface IScriptTaskTimedOut : IEvent;

public sealed record ScriptTaskTimedOutV1(TaskId TaskId, string Output) : IScriptTaskTimedOut
{
    public object Apply(object stateData, EventExecutionInfo eventExecutionInfo)
    {
        var taskStateData = (TaskStateData)stateData;
        var script = taskStateData.Scripts[TaskId];
        script.Status = ScriptTaskStatus.TimedOut;
        script.Output = Output;
        return taskStateData;
    }
}
