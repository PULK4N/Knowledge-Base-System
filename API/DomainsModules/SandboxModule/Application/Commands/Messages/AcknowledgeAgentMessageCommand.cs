using ActionModule.Shared;
using ActionModule.Shared.Models;
using SharedModule.DistributedMessaging.Consuming;

namespace SandboxModule.Application.Commands;

/// <summary>Removes the handed-out message from the agent's queue. False when the delivery ID is not the one in flight.</summary>
public sealed class AcknowledgeAgentMessageCommand(IPullQueue queue) : Command<bool>
{
    public override Task<bool> IsAuthorized(Executor executor) => Task.FromResult(AgentQueueAction.CanConsume(executor));

    public Guid DeliveryId { get; set; }

    public override Task<bool> CanExecute(Executor executor) =>
        Task.FromResult(DeliveryId != Guid.Empty);

    protected override Task<bool> ExecuteInternal(Executor executor) =>
        queue.Acknowledge(AgentQueueAction.QueueOf(executor), DeliveryId, CancellationToken.None);
}
