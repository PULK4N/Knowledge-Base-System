using ActionModule.Shared;
using ActionModule.Shared.Models;
using EventSourcing.Core;
using EventSourcing.Persistence.Interfaces;
using EventSourcing.Shared.Models;
using ProjectModule.Domain;

namespace ProjectModule.Application.Queries;

public abstract class ProjectQuery<TResult>(
    StateCalculator stateCalculator,
    IEventStore eventStore
) : Query<TResult>
{
    protected Task<Dictionary<AggregateId, List<EventPayload>>> GetEvents(
        List<AggregateId> aggregateIds
    ) =>
        eventStore.GetEvents(aggregateIds);

    protected async Task<TStateData?> Replay<TStateData>(
        Dictionary<AggregateId, List<EventPayload>> eventsByAggregate,
        AggregateId aggregateId
    ) where TStateData : class
    {
        if (
            !eventsByAggregate.TryGetValue(
                aggregateId,
                out var persistedEvents
            )
            || persistedEvents.Count == 0
        )
            return null;

        var stateInfo = stateCalculator.Calculate(
            persistedEvents
                .OrderBy(
                    payload =>
                        payload.EventExecutionInfo.OrderNumber
                )
                .ToList(),
            []
        );

        return (TStateData)stateInfo.StateData;
    }

    /// <summary>
    /// The repository a request works in. A managed sandbox key names its sandbox, so the
    /// sandbox's host folder replaces whatever path the container sent (its <c>/workspace</c>).
    /// </summary>
    protected async Task<string> RepositoryPathOf(Executor executor, string requested)
    {
        if (executor.SandboxSession is not { } session)
            return requested;

        var id = AggregateId.FromDatabaseGuid(session.ProjectId.Value);
        var project = await Replay<ProjectStateData>(await GetEvents([id]), id);
        return project is { IsDeleted: false } && project.Sandboxes.TryGetValue(session.SandboxId, out var sandbox)
            ? sandbox.RepositoryPath
            : throw new UnauthorizedAccessException("The key's sandbox no longer exists.");
    }
}
