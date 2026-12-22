using ProjectModule.Shared;
using System.Text.Json;
using AgentTaskModule.Domain;
using AgentTaskModule.Domain.Events;
using AgentTaskModule.Shared;
using EventSourcing.Shared.Interfaces;
using EventSourcing.Shared.Models;
using SharedModule.DistributedMessaging.Publishing;

namespace AgentTaskModule.Application.Hooks;

/// <summary>Sends task prompts, compaction and child results to the sandbox queue.</summary>
public sealed class AgentTaskQueueHook(AgentTaskReader reader, IDeliveryOutbox outbox) : IEventHook
{
    public async Task Execute(EventPayload payload, CancellationToken cancellationToken = default)
    {
        var assignment = await reader.Assignment(new AgentTaskId(payload.EventExecutionInfo.AggregateId.Value));
        switch (payload.EventData)
        {
            case AgentTasksSpawnedV1 spawned:
                foreach (var child in spawned.Tasks)
                    SendTask(assignment, assignment.Find(child.Id)!, child.Prompt);
                SendCompact(assignment, assignment.Find(spawned.ParentId)!);
                break;
            case AgentTaskReopenedV1 reopened:
                var task = assignment.Find(reopened.TaskId)!;
                SendTask(assignment, task, reopened.Prompt);
                SendCompact(assignment, assignment.Find(task.ParentId!.Value)!);
                break;
            case AgentTaskCompletedV1 completed when assignment.Find(completed.TaskId)!.ParentId is { } parentId:
                await SendResult(assignment, assignment.Find(completed.TaskId)!, assignment.Find(parentId)!);
                break;
        }
    }

    private void SendTask(AgentTaskStateData assignment, AgentTask task, string prompt) =>
        Send(assignment, new AgentQueueMessage(AgentQueueMessage.TaskKind, task.ThreadId,
            $"Your task ID is {task.Id.Value}.\n\n{prompt}", null)
        {
            AgentId = task.AgentId.Value, RootTaskId = assignment.Root.Id.Value, TaskId = task.Id.Value
        });

    private void SendCompact(AgentTaskStateData assignment, AgentTask parent) =>
        Send(assignment, new AgentQueueMessage(AgentQueueMessage.CompactKind, parent.ThreadId, null, null)
        {
            AgentId = parent.AgentId.Value
        });

    private async Task SendResult(AgentTaskStateData assignment, AgentTask child, AgentTask parent)
    {
        var remaining = new List<RemainingAgentTask>();
        foreach (var sibling in parent.Children.Values.Where(sibling => !sibling.IsCompleted))
            remaining.Add(new RemainingAgentTask(sibling.Id.Value, await AgentName(sibling)));
        var result = new AgentResultMessage(child.Id.Value, await AgentName(child),
            child.Response!, child.Notes.Count, remaining);
        Send(assignment, new AgentQueueMessage(AgentQueueMessage.MessageKind, parent.ThreadId, result.ToPrompt(), null)
        {
            AgentId = parent.AgentId.Value
        });
    }

    private async Task<string> AgentName(AgentTask task) =>
        (await reader.Agent(task.AgentId))?.UserName ?? "Deleted agent";

    private void Send(AgentTaskStateData assignment, AgentQueueMessage message) =>
        outbox.Send(AgentQueue.ForSandbox(assignment.SandboxId.Value), JsonSerializer.Serialize(message, AgentQueueJson.Options));
}
