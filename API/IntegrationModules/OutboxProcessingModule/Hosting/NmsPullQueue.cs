using System.Collections.Concurrent;
using SharedModule.DistributedMessaging.Consuming;

namespace OutboxProcessingModule.Hosting;

/// <summary>
/// One open transacted subscription per queue, created on first use. The message handed out stays
/// uncommitted until acknowledged, so an API restart or a lost connection returns it to the broker.
/// A message not acknowledged within <see cref="AckTimeout"/> is rolled back at the next pull, so the
/// broker redelivers it and, after its redelivery limit, dead-letters it.
/// </summary>
public sealed class NmsPullQueue(
    IQueueSubscriptionFactory _subscriptions,
    TimeProvider? _time = null
) : IPullQueue, IDisposable
{
    public static readonly TimeSpan AckTimeout = TimeSpan.FromSeconds(60);

    private readonly TimeProvider _clock = _time ?? TimeProvider.System;
    private readonly ConcurrentDictionary<string, Entry> _entries = new(StringComparer.Ordinal);

    public async Task<PulledMessage?> Pull(string queueName, TimeSpan wait, CancellationToken cancellationToken)
    {
        var entry = _entries.GetOrAdd(queueName, _ => new Entry());
        await entry.Lock.WaitAsync(cancellationToken);
        try
        {
            if (entry.InFlight is not null)
            {
                if (_clock.GetUtcNow() - entry.HandedOutAt < AckTimeout)
                    return entry.InFlight;

                await entry.Subscription!.Redeliver(cancellationToken);
                entry.InFlight = null;
            }

            entry.Subscription ??= await _subscriptions.Subscribe(queueName, cancellationToken);
            var body = await entry.Subscription.Receive(wait, cancellationToken);
            if (body is null)
                return null;

            entry.InFlight = new PulledMessage(Guid.NewGuid(), body);
            entry.HandedOutAt = _clock.GetUtcNow();
            return entry.InFlight;
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch
        {
            entry.Reset();
            throw;
        }
        finally
        {
            entry.Lock.Release();
        }
    }

    public Task<bool> Acknowledge(string queueName, Guid deliveryId, CancellationToken cancellationToken) =>
        Finish(queueName, deliveryId, (subscription, token) => subscription.Acknowledge(token), cancellationToken);

    public Task<bool> Reject(string queueName, Guid deliveryId, CancellationToken cancellationToken) =>
        Finish(queueName, deliveryId, (subscription, token) => subscription.Redeliver(token), cancellationToken);

    public void Dispose()
    {
        foreach (var entry in _entries.Values)
            entry.Reset();
    }

    private async Task<bool> Finish(
        string queueName,
        Guid deliveryId,
        Func<IQueueSubscription, CancellationToken, Task> finish,
        CancellationToken cancellationToken
    )
    {
        if (!_entries.TryGetValue(queueName, out var entry))
            return false;

        await entry.Lock.WaitAsync(cancellationToken);
        try
        {
            if (entry.InFlight?.DeliveryId != deliveryId || entry.Subscription is null)
                return false;

            await finish(entry.Subscription, cancellationToken);
            entry.InFlight = null;
            return true;
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch
        {
            entry.Reset();
            throw;
        }
        finally
        {
            entry.Lock.Release();
        }
    }

    private sealed class Entry
    {
        public SemaphoreSlim Lock { get; } = new(1, 1);
        public IQueueSubscription? Subscription { get; set; }
        public PulledMessage? InFlight { get; set; }
        public DateTimeOffset HandedOutAt { get; set; }

        /// <summary>Closing the session rolls back the in-flight message, so the broker redelivers it.</summary>
        public void Reset()
        {
            Subscription?.Dispose();
            Subscription = null;
            InFlight = null;
        }
    }
}
