namespace SharedModule.DistributedMessaging.Publishing;

/// <summary>Publishes a persistent message directly, outside event handling.</summary>
public interface IQueuePublisher
{
    Task Send(string queueName, string body, CancellationToken cancellationToken);
}
