using System.Text.Json;
using EventSourcing.Persistence.Models;
using EventSourcing.Shared.Interfaces;
using EventSourcing.Shared.Models;
using Microsoft.Extensions.Logging.Abstractions;
using OutboxProcessingModule.Application;
using OutboxProcessingModule.Tests.TestModels;
using SharedModule.DistributedMessaging.Hooks;
using SharedModule.DistributedMessaging.Queues;

namespace OutboxProcessingModule.Tests;

[Collection(EventTypeCollection.Name)]
public sealed class HookDeliveryHandlerTests
{
    private readonly AggregateId _aggregateId = new(Guid.NewGuid());
    private readonly RecordingHook _first = new();
    private readonly RecordingHook _second = new();

    [Fact]
    public void TheHandlerOnlyServesTheHooksRole() =>
        Assert.Equal(DeliveryRole.Hooks, Handler().Role);

    [Theory]
    [InlineData("First", 1, 0)]
    [InlineData("Second", 0, 1)]
    [InlineData("Removed", 0, 0)]
    public async Task AMessageRunsOnlyTheHookItNames(string hookName, int firstRuns, int secondRuns)
    {
        await Handler().Handle(Body(hookName), CancellationToken.None);

        Assert.Equal(firstRuns, _first.Received.Count);
        Assert.Equal(secondRuns, _second.Received.Count);
    }

    [Fact]
    public async Task AMessageSentBeforeTheUpdateRunsEveryHookWithTheDeliveredEvent()
    {
        await Handler().Handle(JsonSerializer.Serialize(Row()), CancellationToken.None);

        foreach (var hook in new[] { _first, _second })
        {
            var payload = Assert.Single(hook.Received);
            Assert.Equal(_aggregateId, payload.EventExecutionInfo.AggregateId);
            Assert.Equal(12.5f, ((MoneyDeposited)payload.EventData).Amount);
        }
    }

    [Fact]
    public async Task AFailingHookFailsOnlyItsOwnDelivery()
    {
        _second.Failure = new InvalidOperationException("The hook failed.");

        await Handler().Handle(Body("First"), CancellationToken.None);
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => Handler().Handle(Body("Second"), CancellationToken.None));

        Assert.Single(_first.Received);
    }

    [Fact]
    public async Task ABodyThatIsNotAnOutboxRowFails() =>
        await Assert.ThrowsAnyAsync<Exception>(
            () => Handler().Handle("null", CancellationToken.None));

    private HookDeliveryHandler Handler() => new(
        [
            new FixedHookSource(new() { ["First"] = _first }),
            new FixedHookSource(new() { ["Second"] = _second })
        ],
        NullLogger<HookDeliveryHandler>.Instance);

    private string Body(string hookName) => JsonSerializer.Serialize(new HandlerMessage(hookName, Row()));

    private SerializedPayloadMessage Row()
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
        return row;
    }

    private sealed class FixedHookSource(Dictionary<string, IEventHook> hooks) : IHookSource
    {
        public Task<List<string>> GetHookNames(EventExecutionInfo info, CancellationToken cancellationToken) =>
            Task.FromResult(hooks.Keys.ToList());

        public Task<IEventHook?> Find(string hookName, EventPayload payload, CancellationToken cancellationToken) =>
            Task.FromResult(hooks.GetValueOrDefault(hookName));
    }

    private sealed class RecordingHook : IEventHook
    {
        public Exception? Failure { get; set; }
        public List<EventPayload> Received { get; } = [];

        public Task Execute(EventPayload payload, CancellationToken cancellationToken = default)
        {
            Received.Add(payload);
            return Failure is null ? Task.CompletedTask : Task.FromException(Failure);
        }
    }
}
