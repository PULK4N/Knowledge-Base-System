using EventSourcing.Core.Interfaces;
using EventSourcing.Persistence.Models;
using EventSourcing.Persistence.Serialization;
using EventSourcing.Shared.Models;
using SharedModule.DistributedMessaging.Hooks;
using SharedModule.DistributedMessaging.Projections;
using SharedModule.DistributedMessaging.Queues;

namespace OutboxProcessingModule.Application;

/// <summary>
/// Decides which handlers an outbox row must reach. Every projector and hook gets its own message,
/// so a failure retries only the handler that failed. Handler instances are never touched here.
/// </summary>
public sealed class OutboxQueueResolver(
    IStateMachineDefinitionProvider _definitions,
    IEnumerable<IHookSource> _hookSources
) : IOutboxQueueResolver
{
    public async Task<List<OutboxDispatch>> Resolve(
        List<SerializedPayloadMessage> rows, CancellationToken cancellationToken)
    {
        var dispatches = new List<OutboxDispatch>();
        foreach (var row in rows)
            dispatches.Add(new OutboxDispatch(row, await ResolveDeliveries(row, cancellationToken)));
        return dispatches;
    }

    private async Task<List<HandlerDelivery>> ResolveDeliveries(
        SerializedPayloadMessage row, CancellationToken cancellationToken)
    {
        var info = EventJsonSerializer.Deserialize<EventExecutionInfo>(row.SerializedEventExecutionInfo);
        var projectionsQueue = QueueNames.For(info.StateMachineId, DeliveryRole.Projections);

        if (info.EventName == nameof(ProjectionRefreshRequested))
            return EventJsonSerializer.Deserialize<ProjectionRefreshRequested>(row.SerializedEventData)
                .ProjectorNames
                .Distinct(StringComparer.Ordinal)
                .Select(name => new HandlerDelivery(projectionsQueue, name))
                .ToList();

        var deliveries = ProjectionSelector.SelectNames(_definitions.Get(info.StateMachineId), info.EventName)
            .Select(name => new HandlerDelivery(projectionsQueue, name))
            .ToList();

        var hooksQueue = QueueNames.For(info.StateMachineId, DeliveryRole.Hooks);
        foreach (var source in _hookSources)
            deliveries.AddRange((await source.GetHookNames(info, cancellationToken))
                .Select(name => new HandlerDelivery(hooksQueue, name)));

        return deliveries;
    }
}
