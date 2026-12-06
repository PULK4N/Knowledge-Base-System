namespace SharedModule.DistributedMessaging.Consuming;

/// <summary>A message handed out by <see cref="IPullQueue"/>; the same delivery ID comes back until it is acknowledged.</summary>
public sealed record PulledMessage(Guid DeliveryId, string Body);

/// <summary>
/// Hands out one message at a time from a broker queue to a client that polls over HTTP. The
/// message stays in flight until the client acknowledges it; rejecting it returns it to the
/// broker, which dead-letters it after its redelivery limit.
/// </summary>
public interface IPullQueue
{
    Task<PulledMessage?> Pull(string queueName, TimeSpan wait, CancellationToken cancellationToken);

    Task<bool> Acknowledge(string queueName, Guid deliveryId, CancellationToken cancellationToken);

    Task<bool> Reject(string queueName, Guid deliveryId, CancellationToken cancellationToken);
}
