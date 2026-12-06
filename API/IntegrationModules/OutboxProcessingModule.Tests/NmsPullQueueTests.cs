using OutboxProcessingModule.Hosting;
using SharedModule.DistributedMessaging.Consuming;

namespace OutboxProcessingModule.Tests;

public sealed class NmsPullQueueTests
{
    private const string Queue = "knowledge-base.sandbox.agent.x";
    private static readonly TimeSpan Wait = TimeSpan.FromMilliseconds(5);

    [Fact]
    public async Task TheSameMessageIsHandedOutUntilItIsAcknowledged()
    {
        var subscription = new FakeSubscription([ "first", "second" ]);
        using var queue = new NmsPullQueue(new FakeSubscriptionFactory(subscription));

        var first = await queue.Pull(Queue, Wait, CancellationToken.None);
        var again = await queue.Pull(Queue, Wait, CancellationToken.None);
        Assert.Equal(first, again);

        Assert.True(await queue.Acknowledge(Queue, first!.DeliveryId, CancellationToken.None));
        var second = await queue.Pull(Queue, Wait, CancellationToken.None);

        Assert.Equal("second", second!.Body);
        Assert.Equal(1, subscription.Acknowledged);
    }

    [Fact]
    public async Task AnUnknownDeliveryIdIsNotAcknowledged()
    {
        var subscription = new FakeSubscription([ "first" ]);
        using var queue = new NmsPullQueue(new FakeSubscriptionFactory(subscription));
        await queue.Pull(Queue, Wait, CancellationToken.None);

        Assert.False(await queue.Acknowledge(Queue, Guid.NewGuid(), CancellationToken.None));
        Assert.False(await queue.Acknowledge("other", Guid.NewGuid(), CancellationToken.None));
        Assert.Equal(0, subscription.Acknowledged);
    }

    [Fact]
    public async Task ARejectedMessageGoesBackToTheBroker()
    {
        var subscription = new FakeSubscription([ "first" ]);
        using var queue = new NmsPullQueue(new FakeSubscriptionFactory(subscription));
        var message = await queue.Pull(Queue, Wait, CancellationToken.None);

        Assert.True(await queue.Reject(Queue, message!.DeliveryId, CancellationToken.None));
        Assert.Equal(1, subscription.Redelivered);
    }

    [Fact]
    public async Task AMessageNotAcknowledgedInTimeIsRolledBackAndPulledAgain()
    {
        var clock = new ManualClock();
        var subscription = new FakeSubscription([ "first", "second" ]);
        using var queue = new NmsPullQueue(new FakeSubscriptionFactory(subscription), clock);
        var first = await queue.Pull(Queue, Wait, CancellationToken.None);

        clock.Advance(NmsPullQueue.AckTimeout);
        var next = await queue.Pull(Queue, Wait, CancellationToken.None);

        Assert.Equal(1, subscription.Redelivered);
        Assert.NotEqual(first!.DeliveryId, next!.DeliveryId);
        Assert.False(await queue.Acknowledge(Queue, first.DeliveryId, CancellationToken.None));
    }

    [Fact]
    public async Task AnEmptyQueueReturnsNothing()
    {
        using var queue = new NmsPullQueue(new FakeSubscriptionFactory(new FakeSubscription([ ])));

        Assert.Null(await queue.Pull(Queue, Wait, CancellationToken.None));
    }

    private sealed class ManualClock : TimeProvider
    {
        private DateTimeOffset _now = DateTimeOffset.UtcNow;

        public override DateTimeOffset GetUtcNow() => _now;

        public void Advance(TimeSpan by) => _now += by;
    }
}
