using System.Text.Json;
using EventSourcing.Core.Interfaces;
using EventSourcing.Persistence.Models;
using SharedModule.DistributedMessaging.Consuming;
using SharedModule.DistributedMessaging.Queues;

namespace OutboxProcessingModule.Application;

/// <summary>
/// Runs the hooks the state machine YAML selects for the delivered event. A failing hook rolls the
/// delivery back, so every hook of that event runs again on redelivery; hooks must tolerate that.
/// </summary>
public sealed class HookDeliveryHandler(IEventHookProvider _hooks) : IDeliveryHandler
{
    public DeliveryRole Role => DeliveryRole.Hooks;

    public async Task Handle(string body, CancellationToken cancellationToken)
    {
        var wireRow = JsonSerializer.Deserialize<SerializedPayloadMessage>(body)
            ?? throw new InvalidOperationException("The delivered body is not an outbox row.");
        var payload = wireRow.Deserialize().Payload;

        foreach (var hook in await _hooks.GetHooks(payload, cancellationToken))
        {
            cancellationToken.ThrowIfCancellationRequested();
            await hook.Execute(payload, cancellationToken);
        }
    }
}
