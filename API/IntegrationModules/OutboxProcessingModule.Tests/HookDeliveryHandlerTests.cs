using System.Text.Json;
using EventSourcing.Core.Interfaces;
using EventSourcing.Persistence.Models;
using EventSourcing.Shared.Interfaces;
using EventSourcing.Shared.Models;
using Moq;
using OutboxProcessingModule.Application;
using OutboxProcessingModule.Tests.TestModels;
using SharedModule.DistributedMessaging.Queues;

namespace OutboxProcessingModule.Tests;

[Collection(EventTypeCollection.Name)]
public sealed class HookDeliveryHandlerTests
{
    private readonly AggregateId _aggregateId = new(Guid.NewGuid());

    [Fact]
    public void TheHandlerOnlyServesTheHooksRole() =>
        Assert.Equal(DeliveryRole.Hooks, new HookDeliveryHandler(Mock.Of<IEventHookProvider>()).Role);

    [Fact]
    public async Task EverySelectedHookRunsWithTheDeliveredEvent()
    {
        var first = new RecordingHook();
        var second = new RecordingHook();
        var handler = new HookDeliveryHandler(Provider(first, second));

        await handler.Handle(Body(), CancellationToken.None);

        foreach (var hook in new[] { first, second })
        {
            var payload = Assert.Single(hook.Received);
            Assert.Equal(_aggregateId, payload.EventExecutionInfo.AggregateId);
            Assert.Equal(12.5f, ((MoneyDeposited)payload.EventData).Amount);
        }
    }

    [Fact]
    public async Task AFailingHookFailsTheDelivery()
    {
        var hook = new Mock<IEventHook>();
        hook.Setup(value => value.Execute(It.IsAny<EventPayload>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("The hook failed."));
        var handler = new HookDeliveryHandler(Provider(hook.Object));

        await Assert.ThrowsAsync<InvalidOperationException>(() => handler.Handle(Body(), CancellationToken.None));
    }

    [Fact]
    public async Task ABodyThatIsNotAnOutboxRowFails() =>
        await Assert.ThrowsAnyAsync<Exception>(
            () => new HookDeliveryHandler(Provider()).Handle("null", CancellationToken.None));

    private static IEventHookProvider Provider(params IEventHook[] hooks)
    {
        var provider = new Mock<IEventHookProvider>();
        provider.Setup(value => value.GetHooks(It.IsAny<EventPayload>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(hooks.ToList());
        return provider.Object;
    }

    private string Body()
    {
        var row = SerializedPayloadMessage.FromPayload(new EventPayload
        {
            EventData = new MoneyDeposited { Amount = 12.5f },
            EventExecutionInfo = new EventExecutionInfo
            {
                AggregateId = _aggregateId,
                EventName = nameof(MoneyDeposited),
                StateMachineId = "accounts-state-machine",
                NewState = "Open",
                OrderNumber = 1,
                Timestamp = DateTime.UtcNow,
                EventExecutor = EventExecutor.FromDatabaseGuid(Guid.NewGuid())
            }
        });
        row.Id = 3;
        return JsonSerializer.Serialize(row);
    }

    private sealed class RecordingHook : IEventHook
    {
        public List<EventPayload> Received { get; } = [];

        public Task Execute(EventPayload payload, CancellationToken cancellationToken = default)
        {
            Received.Add(payload);
            return Task.CompletedTask;
        }
    }
}
