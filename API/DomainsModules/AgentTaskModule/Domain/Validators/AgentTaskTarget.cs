using AgentTaskModule.Domain.Events;
using AgentTaskModule.Shared;

namespace AgentTaskModule.Domain.Validators;

/// <summary>The task an event changes; for a spawn that is the parent receiving the children.</summary>
internal static class AgentTaskTarget
{
    public static AgentTaskId Of(object eventData) => eventData switch
    {
        AgentTasksSpawnedV1 spawned => spawned.ParentId,
        AgentTaskThreadBoundV1 bound => bound.TaskId,
        AgentTaskResultHandledV1 handled => handled.TaskId,
        AgentTaskCompletedV1 completed => completed.TaskId,
        AgentTaskReopenedV1 reopened => reopened.TaskId,
        AgentTaskNoteAddedV1 note => note.TaskId,
        _ => throw new ArgumentException($"{eventData.GetType().Name} has no target task.")
    };

    public static AgentTask? Find(object stateData, object eventData) =>
        ((AgentTaskStateData)stateData).Find(Of(eventData));
}
