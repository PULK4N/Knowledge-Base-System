using System.Text.Json;
using ActionModule.Shared;
using ActionModule.Shared.Models;
using SandboxModule.Application.Commands;
using SandboxModule.Application.DTOs;
using SandboxModule.Shared;
using SharedModule.DistributedMessaging.Consuming;

namespace SandboxModule.Application.Queries;

/// <summary>
/// The next message on the calling agent's queue, waiting up to <see cref="WaitSeconds"/>. One
/// message is in flight at a time: it comes back on every pull until it is acknowledged.
/// </summary>
public sealed class PullAgentMessagesQuery(IPullQueue queue) : Query<List<AgentMessageDto>>
{
    public const int MaxWaitSeconds = 25;

    public override Task<bool> IsAuthorized(Executor executor) => Task.FromResult(AgentQueueAction.CanConsume(executor));

    public int WaitSeconds { get; set; }

    protected override async Task<List<AgentMessageDto>> ExecuteInternal(Executor executor)
    {
        var pulled = await queue.Pull(
            AgentQueueAction.QueueOf(executor),
            TimeSpan.FromSeconds(Math.Clamp(WaitSeconds, 0, MaxWaitSeconds)),
            CancellationToken.None);
        if (pulled is null)
            return [];

        var message = JsonSerializer.Deserialize<AgentQueueMessage>(pulled.Body, AgentQueueJson.Options)
            ?? throw new InvalidOperationException("The agent queue holds an empty message.");
        return [new AgentMessageDto(pulled.DeliveryId, message.AgentId, message.MessageId, message.Kind, message.ThreadId, message.Text,
            message.TaskId, message.Attempt, message.ResultId, message.RequestId)];
    }
}
