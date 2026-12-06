using Apache.NMS;
using OutboxProcessingModule.Hosting;

namespace OutboxProcessingModule.IntegrationTests;

/// <summary>
/// Uses the skills hooks queue and its DLQ, which no running API consumes, so a live API never
/// takes these test messages.
/// </summary>
[Collection(ArtemisCollection.Name)]
public sealed class TransactionalSendAndPullQueueTests
{
    private const string Source = ArtemisBroker.HooksQueue;
    private const string Target = ArtemisBroker.HooksQueue + ".dlq";

    private readonly NmsQueueSubscriptionFactory _subscriptions = new(ArtemisBroker.ConnectionFactory());

    public TransactionalSendAndPullQueueTests()
    {
        if (ArtemisBroker.IsReachable)
            ArtemisBroker.Drain(Source, Target);
    }

    [BrokerFact]
    public async Task AMessageSentInTheDeliveryLeavesOnlyWhenTheDeliveryIsAcknowledged()
    {
        Send(Source, "delivery");
        using var subscription = await _subscriptions.Subscribe(Source, CancellationToken.None);

        Assert.Equal("delivery", await subscription.Receive(TimeSpan.FromSeconds(3), CancellationToken.None));
        await subscription.Send(Target, "rolled back", CancellationToken.None);
        await subscription.Redeliver(CancellationToken.None);
        Assert.Empty(ArtemisBroker.ReceiveAll(Target, 0));

        Assert.Equal("delivery", await subscription.Receive(TimeSpan.FromSeconds(15), CancellationToken.None));
        await subscription.Send(Target, "sent", CancellationToken.None);
        await subscription.Acknowledge(CancellationToken.None);

        Assert.Equal(["sent"], ArtemisBroker.ReceiveAll(Target, 1));
        Assert.Null(await subscription.Receive(TimeSpan.FromSeconds(1), CancellationToken.None));
    }

    [BrokerFact]
    public async Task ThePullQueueHandsOutOneMessageUntilItIsAcknowledged()
    {
        Send(Source, "first");
        Send(Source, "second");
        using var queue = new NmsPullQueue(_subscriptions);

        var first = await queue.Pull(Source, TimeSpan.FromSeconds(3), CancellationToken.None);
        Assert.Equal(first, await queue.Pull(Source, TimeSpan.FromSeconds(3), CancellationToken.None));
        Assert.True(await queue.Acknowledge(Source, first!.DeliveryId, CancellationToken.None));

        var second = await queue.Pull(Source, TimeSpan.FromSeconds(3), CancellationToken.None);
        Assert.Equal(("first", "second"), (first.Body, second!.Body));
        Assert.True(await queue.Reject(Source, second.DeliveryId, CancellationToken.None));

        // Rejected: the broker brings it back after the address's redelivery delay.
        var again = await queue.Pull(Source, TimeSpan.FromSeconds(15), CancellationToken.None);
        Assert.Equal("second", again!.Body);
        Assert.True(await queue.Acknowledge(Source, again.DeliveryId, CancellationToken.None));
    }

    [AgentQueueBrokerFact]
    public async Task AnAgentQueueIsCreatedByTheFirstMessageSentToIt()
    {
        var agentQueue = "knowledge-base.sandbox.agent." + Guid.NewGuid().ToString("D");
        Send(Source, "delivery");
        using (var subscription = await _subscriptions.Subscribe(Source, CancellationToken.None))
        {
            await subscription.Receive(TimeSpan.FromSeconds(3), CancellationToken.None);
            await subscription.Send(agentQueue, "{\"kind\":\"message\"}", CancellationToken.None);
            await subscription.Acknowledge(CancellationToken.None);
        }

        using var queue = new NmsPullQueue(_subscriptions);
        var message = await queue.Pull(agentQueue, TimeSpan.FromSeconds(3), CancellationToken.None);

        Assert.Equal("{\"kind\":\"message\"}", message!.Body);
        Assert.True(await queue.Acknowledge(agentQueue, message.DeliveryId, CancellationToken.None));
    }

    private static void Send(string queueName, string body)
    {
        using var connection = ArtemisBroker.Connect();
        using var session = connection.CreateSession(AcknowledgementMode.AutoAcknowledge);
        using var producer = session.CreateProducer(session.GetQueue(queueName));
        producer.Send(session.CreateTextMessage(body));
    }
}
