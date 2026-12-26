using ProjectModule.Shared;
using System.Text.Json;
using TaskModule.Domain;
using TaskModule.Domain.Events;
using TaskModule.Shared;
using EventSourcing.Shared.Interfaces;
using EventSourcing.Shared.Models;
using SharedModule.DistributedMessaging.Publishing;

namespace TaskModule.Application.Hooks;

/// <summary>Sends task prompts, compaction and child results to the sandbox queue.</summary>
public sealed class AgentTaskQueueHook(TaskReader reader, IDeliveryOutbox outbox) : IEventHook
{
    public async Task Execute(EventPayload payload, CancellationToken cancellationToken = default)
    {
        var taskStateData = await reader.GetTaskStateData(new TaskId(payload.EventExecutionInfo.AggregateId.Value));
        switch (payload.EventData)
        {
            case AgentTasksSpawnedV1 spawned:
                foreach (var child in spawned.Tasks)
                    SendTask(taskStateData, taskStateData.Agents[child.Id], child.Prompt);
                SendCompact(taskStateData.Agents[spawned.ParentId]);
                break;
            case AgentTaskReopenedV1 reopened:
                var task = taskStateData.Agents[reopened.TaskId];
                SendTask(taskStateData, task, reopened.Prompt);
                SendCompact(taskStateData.Agents[task.ParentId!.Value]);
                break;
            case AgentTaskCompletedV1 completed when taskStateData.Agents[completed.TaskId].ParentId is { } parentId:
                await SendResult(taskStateData, taskStateData.Agents[completed.TaskId], taskStateData.Agents[parentId]);
                break;
        }
    }

    private void SendTask(TaskStateData taskStateData, AgentTask task, string prompt) =>
        Send(task, new AgentQueueMessage(AgentQueueMessage.TaskKind, task.CurrentAttempt.ThreadId,
            $"Your task ID is {task.Id.Value}.\n\n{prompt}", null)
        {
            AgentId = task.AgentId.Value, RootTaskId = taskStateData.Id.Value, TaskId = task.Id.Value
        });

    private void SendCompact(AgentTask parent) =>
        Send(parent, new AgentQueueMessage(AgentQueueMessage.CompactKind, parent.CurrentAttempt.ThreadId, null, null)
        {
            AgentId = parent.AgentId.Value
        });

    private async Task SendResult(TaskStateData taskStateData, AgentTask child, AgentTask parent)
    {
        var remaining = new List<RemainingAgentTask>();
        foreach (var siblingId in parent.Children)
        {
            var sibling = taskStateData.Agents[siblingId];
            if (!sibling.CurrentAttempt.IsCompleted)
                remaining.Add(new RemainingAgentTask(sibling.Id.Value, await AgentName(sibling)));
        }
        var result = new AgentResultMessage(child.Id.Value, await AgentName(child),
            child.CurrentAttempt.Response!, child.Notes.Count, remaining);
        Send(parent, new AgentQueueMessage(AgentQueueMessage.MessageKind, parent.CurrentAttempt.ThreadId, result.ToPrompt(), null)
        {
            AgentId = parent.AgentId.Value
        });
    }

    private async Task<string> AgentName(AgentTask task) =>
        (await reader.Agent(task.AgentId))?.UserName ?? "Deleted agent";

    private void Send(AgentTask recipient, AgentQueueMessage message) =>
        outbox.Send(AgentQueue.ForSandbox(recipient.SandboxId.Value), JsonSerializer.Serialize(message, AgentQueueJson.Options));
}
