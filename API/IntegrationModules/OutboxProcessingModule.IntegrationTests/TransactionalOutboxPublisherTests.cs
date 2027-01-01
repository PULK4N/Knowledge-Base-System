using EventSourcing.Persistence.Models;
using Microsoft.Extensions.Logging.Abstractions;
using OutboxProcessingModule.Application;
using OutboxProcessingModule.Hosting;
using OutboxProcessingModule.Tests;

namespace OutboxProcessingModule.IntegrationTests;

[Collection(ArtemisCollection.Name)]
public sealed class TransactionalOutboxPublisherTests : IDisposable
{
    private readonly NmsConnectionManager _connections = new(
        ArtemisBroker.ConnectionFactory(), NullLogger<NmsConnectionManager>.Instance);

    private readonly TransactionalOutboxPublisher _publisher;

    public TransactionalOutboxPublisherTests()
    {
        _publisher = new TransactionalOutboxPublisher(
            _connections, NullLogger<TransactionalOutboxPublisher>.Instance);

        if (ArtemisBroker.IsReachable)
            ArtemisBroker.Drain(
                ArtemisBroker.ProjectionsQueue, ArtemisBroker.HooksQueue);
    }

    public void Dispose() => _connections.Dispose();

    [BrokerFact]
    public async Task ARowBoundForTwoQueuesReachesBoth()
    {
        var row = Row();

        await _publisher.Publish(
            [
                new OutboxDispatch(
                    row, [ Delivery(ArtemisBroker.ProjectionsQueue), Delivery(ArtemisBroker.HooksQueue) ])
            ],
            CancellationToken.None);

        var projections = ArtemisBroker.ReceiveAll(ArtemisBroker.ProjectionsQueue, 1);
        var hooks = ArtemisBroker.ReceiveAll(ArtemisBroker.HooksQueue, 1);

        Assert.Equal(row.Id, IdOf(Assert.Single(projections)));
        Assert.Equal(row.Id, IdOf(Assert.Single(hooks)));
    }

    [BrokerFact]
    public async Task AFailedSendRollsBackEverySendThatCameBeforeIt()
    {
        var delivered = Row();
        var undeliverable = Row();

        await Assert.ThrowsAsync<BatchPublicationException>(
            () => _publisher.Publish(
                [
                    new OutboxDispatch(
                        delivered,
                        [ Delivery(ArtemisBroker.ProjectionsQueue), Delivery(ArtemisBroker.HooksQueue) ]),
                    new OutboxDispatch(
                        undeliverable, [ Delivery(ArtemisBroker.UnprovisionedQueue) ])
                ],
                CancellationToken.None));

        Assert.Empty(ArtemisBroker.ReceiveAll(ArtemisBroker.ProjectionsQueue, 1));
        Assert.Empty(ArtemisBroker.ReceiveAll(ArtemisBroker.HooksQueue, 1));
    }

    [BrokerFact]
    public async Task NothingIsDeliveredWhenTheAttemptIsCancelledBeforeTheCommit()
    {
        using var cancellation = new CancellationTokenSource();

        var task = _publisher.Publish(
            [
                new OutboxDispatch(Row(), [ Delivery(ArtemisBroker.ProjectionsQueue) ]),
                new OutboxDispatch(Row(), [ Delivery(ArtemisBroker.ProjectionsQueue) ])
            ],
            cancellation.Token);

        cancellation.Cancel();

        await Assert.ThrowsAsync<BatchPublicationException>(() => task);
        Assert.Empty(ArtemisBroker.ReceiveAll(ArtemisBroker.ProjectionsQueue, 1));
    }

    [BrokerFact]
    public async Task ARowThatResolvesToNoQueueSendsNothing()
    {
        await _publisher.Publish(
            [ new OutboxDispatch(Row(), [ ]) ], CancellationToken.None);

        Assert.Empty(ArtemisBroker.ReceiveAll(ArtemisBroker.ProjectionsQueue, 1));
        Assert.Empty(ArtemisBroker.ReceiveAll(ArtemisBroker.HooksQueue, 1));
    }

    [BrokerFact]
    public async Task ThePublishedBodyIsTheStoredRowAndDeserializesBack()
    {
        var row = Row();

        await _publisher.Publish(
            [ new OutboxDispatch(row, [ Delivery(ArtemisBroker.ProjectionsQueue) ]) ],
            CancellationToken.None);

        var body = Assert.Single(
            ArtemisBroker.ReceiveAll(ArtemisBroker.ProjectionsQueue, 1));
        var message = HandlerMessage.Read(body);
        var wireRow = message.Row;

        Assert.Equal("Handler", message.HandlerName);

        Assert.Equal(row.Id, wireRow.Id);
        Assert.Equal(row.AggregateId, wireRow.AggregateId);
        Assert.Equal(
            row.SerializedEventExecutionInfo, wireRow.SerializedEventExecutionInfo);
        Assert.Equal(row.SerializedEventData, wireRow.SerializedEventData);
    }

    /// <summary>
    /// The bug this guards: the manager kept a connection whose socket the
    /// broker had closed, and every later cycle failed with "TcpTransport is
    /// closed" until the process restarted.
    /// </summary>
    [BrokerFact]
    public async Task APublishSucceedsAfterTheBrokerDroppedTheConnection()
    {
        var others = await ArtemisBroker.ConnectionIds();

        var first = Row();
        await _publisher.Publish(
            [ new OutboxDispatch(first, [ Delivery(ArtemisBroker.ProjectionsQueue) ]) ],
            CancellationToken.None);

        var mine = (await ArtemisBroker.ConnectionIds()).Except(others).ToList();
        Assert.NotEmpty(mine);
        await ArtemisBroker.CloseConnections(mine);

        var second = Row();
        await _publisher.Publish(
            [ new OutboxDispatch(second, [ Delivery(ArtemisBroker.ProjectionsQueue) ]) ],
            CancellationToken.None);

        var bodies = ArtemisBroker.ReceiveAll(ArtemisBroker.ProjectionsQueue, 2);
        Assert.Equal([ first.Id, second.Id ], bodies.Select(IdOf));
    }

    private static long _nextId = 1;

    private static SerializedPayloadMessage Row()
    {
        var row = TestData.Row(
            TestData.ExecutionInfo("skills-state-machine", "SkillCreatedV1"));
        row.Id = Interlocked.Increment(ref _nextId);
        return row;
    }

    private static HandlerDelivery Delivery(string queueName) => new(queueName, "Handler");

    private static long IdOf(string body) => HandlerMessage.Read(body).Row.Id;
}
