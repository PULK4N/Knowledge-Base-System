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

        var events = message.Role == PromptHookMessageRoles.Assistant
            ? await Complete(payload.EventExecutionInfo.EventExecutor, session, message.Text)
            : await MarkResultHandled(payload.EventExecutionInfo.EventExecutor, session, message.Text);
        if (events.Count > 0)
            await handler.ExecuteEvents(events);
    }

    private async Task<List<EventPayload>> Complete(EventExecutor executor, MemoryStateData session, string response)
    {
        var taskStateData = await reader.GetTaskStateData(session.RootTaskId!.Value);
        var task = taskStateData.Agents[session.TaskId!.Value];
        if (task.CurrentAttempt.IsCompleted || AgentTaskHierarchy.HasUnfinishedChildren(taskStateData, task))
            return [];

        var events = new List<EventPayload>
        {
            EventPayload.Create(executor, taskStateData.Id, StateMachineIds.Tasks, new AgentTaskCompletedV1(task.Id, response))
        };
        if (task.ParentId is null)
            events.Add(EventPayload.Create(executor, session.Id, StateMachineIds.Memory, new MemoryRootTaskArchivedV1(task.Id)));
        return events;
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
