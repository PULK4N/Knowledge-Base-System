using EventSourcing.Shared.Interfaces;
using EventSourcing.Shared.Models;

namespace SharedModule.DistributedMessaging.Hooks;

/// <summary>
/// One place hooks come from, such as the state machine YAML. The publisher asks it which hooks an
/// event starts, and the consumer asks it for the one hook a message names. Hook names must be
/// unique across all sources.
/// </summary>
public interface IHookSource
{
    /// <summary>Called for every published event, so it reads only the execution info.</summary>
    Task<List<string>> GetHookNames(EventExecutionInfo info, CancellationToken cancellationToken);

    /// <summary>Null when this source has no such hook for the event any more.</summary>
    Task<IEventHook?> Find(string hookName, EventPayload payload, CancellationToken cancellationToken);
}
