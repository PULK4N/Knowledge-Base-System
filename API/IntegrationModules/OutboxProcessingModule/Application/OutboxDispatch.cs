using EventSourcing.Persistence.Models;

namespace OutboxProcessingModule.Application;

/// <summary>One projector or hook that must run, and the queue its message goes to.</summary>
public sealed record HandlerDelivery(string QueueName, string HandlerName);

/// <summary>
/// A claimed outbox row together with one delivery per handler. An empty
/// list means the row is finished without a broker send.
/// </summary>
public sealed record OutboxDispatch(
    SerializedPayloadMessage Row,
    List<HandlerDelivery> Deliveries
);
