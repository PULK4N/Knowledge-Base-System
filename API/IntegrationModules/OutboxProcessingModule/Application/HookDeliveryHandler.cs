using EventSourcing.Shared.Interfaces;
using EventSourcing.Shared.Models;
using Microsoft.Extensions.Logging;
using SharedModule.DistributedMessaging.Consuming;
using SharedModule.DistributedMessaging.Hooks;
using SharedModule.DistributedMessaging.Queues;

namespace OutboxProcessingModule.Application;

/// <summary>
/// Runs the one hook a message names. A failing hook rolls its delivery back, so only that hook
/// runs again on redelivery; hooks must tolerate that.
/// </summary>
public sealed class HookDeliveryHandler(
    IEnumerable<IHookSource> _sources,
    ILogger<HookDeliveryHandler> _logger
) : IDeliveryHandler
{
    public DeliveryRole Role => DeliveryRole.Hooks;

    public async Task Handle(string body, CancellationToken cancellationToken)
    {
        var message = HandlerMessage.Read(body);
        var payload = message.Row.Deserialize().Payload;

        var hookNames = message.IsForEveryHandler
            ? await AllHookNames(payload.EventExecutionInfo, cancellationToken)
            : [ message.HandlerName ];

        foreach (var hookName in hookNames)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var hook = await Find(hookName, payload, cancellationToken);
            if (hook is null)
                _logger.LogWarning(
                    "Skipped hook {HookName} for {EventName}: it is no longer selected for this event.",
                    hookName, payload.EventExecutionInfo.EventName);
            else
                await hook.Execute(payload, cancellationToken);
        }
    }

    private async Task<List<string>> AllHookNames(
        EventExecutionInfo info, CancellationToken cancellationToken)
    {
        var names = new List<string>();
        foreach (var source in _sources)
            names.AddRange(await source.GetHookNames(info, cancellationToken));
        return names;
    }

    private async Task<IEventHook?> Find(
        string hookName, EventPayload payload, CancellationToken cancellationToken)
    {
        foreach (var source in _sources)
            if (await source.Find(hookName, payload, cancellationToken) is { } hook)
                return hook;
        return null;
    }
}
