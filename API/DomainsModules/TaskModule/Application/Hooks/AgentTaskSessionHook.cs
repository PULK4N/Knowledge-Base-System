using TaskModule.Domain;
using TaskModule.Domain.Events;
using EventSourcing.Core;
using EventSourcing.Shared.Interfaces;
using EventSourcing.Shared.Models;
using MemoryModule.Domain;
using MemoryModule.Domain.Events;
using MemoryModule.Domain.Models;
using SharedModule.Constants;

namespace TaskModule.Application.Hooks;

/// <summary>
/// Follows a task session's prompts: a final assistant response completes the task once its children are done,
/// and a prompt carrying a child's result marks that result as handled.
/// </summary>
public sealed class AgentTaskSessionHook(StateMachineHandler handler, TaskReader reader) : IEventHook
{
    public async Task Execute(EventPayload payload, CancellationToken cancellationToken = default)
    {
        var recorded = (CodexPromptHookRecordedV1)payload.EventData;
        var session = await reader.Session(payload.EventExecutionInfo.AggregateId);
        if (session?.RootTaskId is null || PromptHookPayload.Find(recorded.Payload) is not { } message)
            return;

        if (message.Role == PromptHookMessageRoles.Assistant)
        {
            await Complete(payload.EventExecutionInfo.EventExecutor, session, message.Text);
            return;
        }

        var events = await MarkResultHandled(payload.EventExecutionInfo.EventExecutor, session, message.Text);
        if (events.Count > 0)
            await handler.ExecuteEvents(events);
    }

    private async Task Complete(EventExecutor executor, MemoryStateData session, string response)
    {
        var taskStateData = await reader.GetTaskStateData(session.RootTaskId!.Value);
        var task = taskStateData.Agents[session.TaskId!.Value];
        if (task.CurrentAttempt.IsCompleted || task.CurrentAttempt.ThreadId != session.ThreadId.Value ||
            AgentTaskHierarchy.HasUnfinishedChildren(taskStateData, task))
            return;

        var completed = EventPayload.Create(executor, taskStateData.Id, StateMachineIds.Tasks,
            new AgentTaskCompletedV1(task.Id, response));
        if (taskStateData.CurrentStepNumber > 0 && task.ParentId is null)
        {
            if (!SequenceProgress.IsInCurrentStep(taskStateData, task) || string.IsNullOrWhiteSpace(response))
                return;

            // Decide advancement from the state that includes this reply, in the same write.
            await handler.ExecuteEvents(completed, states =>
            {
                var updatedTaskStateData = (TaskStateData)states[0].StateData;
                if (!SequenceProgress.CurrentStepFinished(updatedTaskStateData))
                    return [];

                IEvent next = updatedTaskStateData.CurrentStepNumber == updatedTaskStateData.Steps.Count
                    ? new TaskSequenceCompletedV1()
                    : new TaskStepStartedV1(updatedTaskStateData.CurrentStepNumber + 1);
                return [EventPayload.Create(executor, updatedTaskStateData.Id, StateMachineIds.Tasks, next)];
            });
            return;
        }

        var events = new List<EventPayload> { completed };
        if (task.Id == session.RootTaskId)
            events.Add(EventPayload.Create(executor, session.Id, StateMachineIds.Memory, new MemoryRootTaskArchivedV1(task.Id)));
        await handler.ExecuteEvents(events);
    }

    private async Task<List<EventPayload>> MarkResultHandled(EventExecutor executor, MemoryStateData session, string prompt)
    {
        if (AgentResultMessage.ChildOf(prompt) is not { } childId)
            return [];
        var taskStateData = await reader.GetTaskStateData(session.RootTaskId!.Value);
        var child = taskStateData.Agents.GetValueOrDefault(childId);
        if (child is null || child.ParentId != session.TaskId ||
            !child.CurrentAttempt.IsCompleted || child.CurrentAttempt.IsResultHandledByParent)
            return [];

        return [EventPayload.Create(executor, taskStateData.Id, StateMachineIds.Tasks, new AgentTaskResultHandledV1(childId))];
    }
}
