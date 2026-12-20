using EventSourcing.Shared.Interfaces;
using EventSourcing.Shared.Models;
using SandboxModule.Shared;
using System.Collections.Immutable;

namespace SandboxModule.Domain.Events;

public interface ITaskDelegated : IEvent;

public sealed record TaskDelegatedV1(Guid ExecutionId, ImmutableArray<TaskId> Children, int Attempt) : ITaskDelegated
{
    public object Apply(object stateData, EventExecutionInfo eventExecutionInfo)
    {
        var task = (TaskStateData)stateData;
        task.Delegated = true;
        foreach (var id in Children)
        {
            if (!task.Children.Contains(id))
                task.Children.Add(id);
            task.Outstanding.Add(id, Attempt);
        }
        return task;
    }
}
