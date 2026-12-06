namespace SharedModule.DistributedMessaging.Publishing;

public sealed record OutgoingMessage(string QueueName, string Body);

/// <summary>
/// Messages a delivery handler wants sent. The queue worker sends them in the same broker
/// transaction that acknowledges the delivery, so a crash can neither lose them nor send them twice
/// for one successful acknowledgement.
/// </summary>
public interface IDeliveryOutbox
{
    IReadOnlyList<OutgoingMessage> Messages { get; }

    void Send(string queueName, string body);
}

/// <summary>Scoped: one per delivery.</summary>
public sealed class DeliveryOutbox : IDeliveryOutbox
{
    private readonly List<OutgoingMessage> _messages = [];

    public IReadOnlyList<OutgoingMessage> Messages => _messages;

    public void Send(string queueName, string body) =>
        _messages.Add(new OutgoingMessage(queueName, body));
}
