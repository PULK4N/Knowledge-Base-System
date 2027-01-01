using System.Text.Json;
using Apache.NMS;
using Microsoft.Extensions.Logging;
using OutboxProcessingModule.Application;

namespace OutboxProcessingModule.Hosting;

/// <summary>
/// Sends every message of a claimed set on one transactional session and
/// commits once. A partial publish would run some handlers and silently drop
/// others, so there is no per-message commit and no parallel send.
/// </summary>
public sealed class TransactionalOutboxPublisher(
    NmsConnectionManager _connections,
    ILogger<TransactionalOutboxPublisher> _logger
) : IOutboxPublisher
{
    public async Task Publish(
        List<OutboxDispatch> dispatches, CancellationToken cancellationToken)
    {
        var connection = await _connections.Get(cancellationToken);
        ISession? session = null;

        try
        {
            // Inside the try on purpose: a connection the client has given up
            // on fails right here, and that failure must reach Reset below or
            // the dead object is handed to every following cycle.
            session = connection.CreateSession(AcknowledgementMode.Transactional);

            foreach (var dispatch in dispatches)
            {
                foreach (var delivery in dispatch.Deliveries)
                {
                    cancellationToken.ThrowIfCancellationRequested();

                    using var producer = session.CreateProducer(
                        session.GetQueue(delivery.QueueName));
                    producer.DeliveryMode = MsgDeliveryMode.Persistent;

                    // The stored row travels unchanged. Copying it never re-serializes
                    // the event, so dispatch cannot change the event schema.
                    var body = JsonSerializer.Serialize(
                        new HandlerMessage(delivery.HandlerName, dispatch.Row));

                    await producer.SendAsync(session.CreateTextMessage(body));
                }
            }

            cancellationToken.ThrowIfCancellationRequested();
            await session.CommitAsync();
        }
        catch (Exception publishError)
        {
            await Rollback(session);

            // The connection may be broken, and a failed commit response can
            // also mean the outcome is unknown.
            _connections.Reset();
            throw new BatchPublicationException(publishError);
        }
        finally
        {
            session?.Dispose();
        }
    }

    private async Task Rollback(ISession? session)
    {
        if (session is null)
            return;

        try
        {
            await session.RollbackAsync();
        }
        catch (Exception rollbackError)
        {
            _logger.LogWarning(
                rollbackError, "Rolling back the dispatch transaction failed.");
        }
    }
}
