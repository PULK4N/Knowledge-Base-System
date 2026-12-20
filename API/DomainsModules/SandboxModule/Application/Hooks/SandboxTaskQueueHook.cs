using System.Text.Json;
using EventSourcing.Shared.Interfaces;
using EventSourcing.Shared.Models;
using SandboxModule.Application.Tasks;
using SandboxModule.Domain.Events;
using SandboxModule.Shared;
using SharedModule.DistributedMessaging.Publishing;

namespace SandboxModule.Application.Hooks;

public sealed class SandboxTaskQueueHook(SandboxTasks tasks, IDeliveryOutbox outbox) : IEventHook
{
    public async Task Execute(EventPayload payload, CancellationToken cancellationToken = default)
    {
        var task = await tasks.Get(new TaskId(payload.EventExecutionInfo.AggregateId.Value));
        var result = payload.EventData as TaskChildFinishedV1;
        var attempt = payload.EventData switch
        {
            TaskCreatedV1 { ParentTaskId: not null } => 1,
            TaskReopenedV1 reopened => reopened.Attempt,
            TaskChildFinishedV1 finished when task.Results.ContainsKey(finished.ResultId) => task.Attempt,
            _ => 0
        };
        if (attempt != task.Attempt || task.Terminal || (result is null && task.Phase != TaskPhase.Queued))
            return;

        var message = new AgentQueueMessage(result is null ? "task" : "agent_result",
            task.ThreadId, result is null ? task.Prompt : null, null)
        {
            AgentId = task.AgentId.Value, TaskId = task.Id.Value, Attempt = attempt, ResultId = result?.ResultId,
            MessageId = result?.ResultId
        };
        outbox.Send(AgentQueue.ForSandbox(task.SandboxId.Value),
            JsonSerializer.Serialize(message, AgentQueueJson.Options));
    }
}
