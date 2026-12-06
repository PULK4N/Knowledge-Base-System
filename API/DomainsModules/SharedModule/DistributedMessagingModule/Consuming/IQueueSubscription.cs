namespace SharedModule.DistributedMessaging.Consuming;

/// <summary>
/// One transactional consumer on one queue. Acknowledge commits the delivery,
/// Redeliver rolls it back so the broker retries and eventually dead-letters.
/// </summary>
public interface IQueueSubscription : IDisposable
{
    Task<string?> Receive(TimeSpan timeout, CancellationToken cancellationToken);

    Task Acknowledge(CancellationToken cancellationToken);

    Task Redeliver(CancellationToken cancellationToken);

    /// <summary>Sends a message in the same transaction; it is delivered only if Acknowledge commits.</summary>
    Task Send(string queueName, string body, CancellationToken cancellationToken);
}

public interface IQueueSubscriptionFactory
{
    Task<IQueueSubscription> Subscribe(
        string queueName, CancellationToken cancellationToken);
}
