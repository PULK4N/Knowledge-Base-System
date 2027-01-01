using EventSourcing.Shared.Interfaces;
using EventSourcing.Shared.Models;

namespace SharedModule.DistributedMessaging.Projections;

/// <summary>
/// Asks for the named projectors to run again on an aggregate's current state. It is written only
/// to the outbox, never to an event stream, and no state machine lists it, so it runs no hooks.
/// </summary>
public sealed record ProjectionRefreshRequested(List<string> ProjectorNames) : IEvent
{
    public object Apply(object stateData, EventExecutionInfo eventExecutionInfo) =>
        throw new NotSupportedException("A projection refresh request is not part of any event stream.");
}
