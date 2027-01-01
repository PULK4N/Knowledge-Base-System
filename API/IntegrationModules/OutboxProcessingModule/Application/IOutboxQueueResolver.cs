using EventSourcing.Persistence.Models;

namespace OutboxProcessingModule.Application;

public interface IOutboxQueueResolver
{
    Task<List<OutboxDispatch>> Resolve(
        List<SerializedPayloadMessage> rows, CancellationToken cancellationToken);
}
