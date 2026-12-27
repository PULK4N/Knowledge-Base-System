using EventSourcing.Shared.Interfaces;
using EventSourcing.Shared.Models;
using TaskModule.Shared;

namespace TaskModule.Domain.Events;

public interface IScriptTaskSucceeded : IEvent;

public sealed record ScriptTaskSucceededV1(TaskId TaskId, string Output) : IScriptTaskSucceeded
{
    public object Apply(object stateData, EventExecutionInfo eventExecutionInfo)
    {
        var taskStateData = (TaskStateData)stateData;
        var script = taskStateData.Scripts[TaskId];
        script.Status = ScriptTaskStatus.Succeeded;
        script.Output = Output;
        return taskStateData;
    }
}
