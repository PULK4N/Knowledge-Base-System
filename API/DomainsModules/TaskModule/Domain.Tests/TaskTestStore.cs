using EventSourcing.Persistence.Interfaces;
using EventSourcing.Shared.Models;

namespace TaskModule.Domain.Tests;

internal sealed class TaskTestStore : IEventStoreWithOutbox
{
    public List<EventPayload> Written { get; } = [];

    public Task<Dictionary<AggregateId, List<EventPayload>>> GetEvents(List<AggregateId> aggregateIds) =>
        Task.FromResult(aggregateIds.ToDictionary(id => id,
            id => Written.Where(payload => payload.EventExecutionInfo.AggregateId == id).ToList()));

    public Task Write(Dictionary<AggregateId, StateInfo> stateInfos)
    {
        Written.AddRange(stateInfos.Values.SelectMany(state => state.LastExecutedPayloads));
        return Task.CompletedTask;
    }
}
