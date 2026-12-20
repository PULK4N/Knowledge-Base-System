using Apache.NMS;
using SharedModule.DistributedMessaging.Publishing;

namespace OutboxProcessingModule.Hosting;

public sealed class NmsQueuePublisher(NmsConnectionManager connections) : IQueuePublisher
{
    public async Task Send(string queueName, string body, CancellationToken cancellationToken)
    {
        var connection = await connections.Get(cancellationToken);
        using var session = connection.CreateSession(AcknowledgementMode.Transactional);
        using var producer = session.CreateProducer(session.GetQueue(queueName));
        producer.DeliveryMode = MsgDeliveryMode.Persistent;
        producer.Send(session.CreateTextMessage(body));
        await session.CommitAsync();
    }
}
