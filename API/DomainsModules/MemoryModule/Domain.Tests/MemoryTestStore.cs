using EventSourcing.Core;
using EventSourcing.Core.Interfaces;
using EventSourcing.Core.Providers;
using EventSourcing.Persistence.Interfaces;
using EventSourcing.Shared.Interfaces;
using EventSourcing.Shared.Models;
using SharedModule.Constants;

namespace MemoryModule.Domain.Tests;

internal sealed class MemoryTestStore : IEventStoreWithOutbox, IStateDataProvider
{
    private static readonly YamlStateMachineDefinitionProvider Definitions;
    public StateMachineHandler Handler { get; }
    public List<EventPayload> Written { get; } = [];

    static MemoryTestStore()
    {
        DatabaseFriendlyGuidGenerator.SetDefaultGuidGenerationDatabase(UUIDNext.Database.PostgreSql);
        Definitions = MemoryStateMachineDefinitionTests.Definitions;
    }

    public MemoryTestStore()
    {
        Handler = new StateMachineHandler(
            new StateCalculator(new OrderNumberHelper(), this, new EventValidatorProvider(Definitions), Definitions),
            this);
    }

    public object GetStateDataByStateMachine(string stateMachineId, AggregateId aggregateId) =>
        stateMachineId switch
        {
            StateMachineIds.Memory => new MemoryStateData(aggregateId),
            StateMachineIds.SessionAggregateMap => new SessionAggregateMapStateData(aggregateId),
            _ => throw new InvalidOperationException(stateMachineId)
        };

    public Task Append(AggregateId id, IEvent data) =>
        Append(id, data, EventExecutor.FromDatabaseGuid(Guid.NewGuid()));

    public Task Append(AggregateId id, IEvent data, EventExecutor executor) =>
        Handler.ExecuteEvents(EventPayload.Create(executor, id, StateMachineIds.Memory, data));

    public async Task<MemoryStateData> Read(AggregateId id) =>
        (MemoryStateData)(await Handler.GetByAggregateId(id))!.StateData;

    public Task Write(Dictionary<AggregateId, StateInfo> stateInfos)
    {
        Written.AddRange(stateInfos.Values.SelectMany(info => info.LastExecutedPayloads));
        return Task.CompletedTask;
    }

    public Task<Dictionary<AggregateId, List<EventPayload>>> GetEvents(List<AggregateId> aggregateIds) =>
        Task.FromResult(aggregateIds.ToDictionary(id => id,
            id => Written.Where(payload => payload.EventExecutionInfo.AggregateId == id).ToList()));
}
