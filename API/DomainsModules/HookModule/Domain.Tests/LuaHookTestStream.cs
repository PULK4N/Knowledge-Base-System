using EventSourcing.Core;
using EventSourcing.Core.Interfaces;
using EventSourcing.Core.Providers;
using EventSourcing.Persistence.Interfaces;
using EventSourcing.Shared.Interfaces;
using EventSourcing.Shared.Models;
using Microsoft.Extensions.DependencyInjection;
using SharedModule.Constants;

namespace HookModule.Domain.Tests;

/// <summary>Hook streams in memory, behind the real YAML and validators.</summary>
public sealed class LuaHookTestStream : IEventStoreWithOutbox, IEventStore
{
    static LuaHookTestStream() =>
        new ServiceCollection().RegisterEventSourcingCore(typeof(LuaHookStateData).Assembly);

    public LuaHookTestStream()
    {
        Definitions = new YamlStateMachineDefinitionProvider(Path.Combine(AppContext.BaseDirectory, "StateMachines"));
        Calculator = new StateCalculator(new OrderNumberHelper(), new StateProvider(),
            new EventValidatorProvider(Definitions), Definitions);
        Handler = new StateMachineHandler(Calculator, this);
    }

    public IStateMachineDefinitionProvider Definitions { get; }
    public StateCalculator Calculator { get; }
    public StateMachineHandler Handler { get; }
    public List<EventPayload> Written { get; } = [];
    public AggregateId Id { get; } = AggregateId.FromDatabaseGuid(Guid.NewGuid());

    public async Task<LuaHookStateData> Write(params IEvent[] changes)
    {
        LuaHookStateData? state = null;
        foreach (var change in changes)
            state = (LuaHookStateData)(await Handler.ExecuteEvents(EventPayload.Create(
                EventExecutor.FromDatabaseGuid(StateDataAggregateIds.AdministratorAccount), Id,
                StateMachineIds.Hooks, change))).StateData;
        return state!;
    }

    public async Task<LuaHookStateData> Replay() =>
        (LuaHookStateData)(await Handler.GetByAggregateId(Id))!.StateData;

    public Task<Dictionary<AggregateId, List<EventPayload>>> GetEvents(List<AggregateId> aggregateIds) =>
        Task.FromResult(aggregateIds.ToDictionary(
            id => id, id => Written.Where(payload => payload.EventExecutionInfo.AggregateId == id).ToList()));

    public Task Write(Dictionary<AggregateId, StateInfo> stateInfos) => Write(stateInfos.Values.ToList());

    public Task Write(List<StateInfo> stateInfos)
    {
        Written.AddRange(stateInfos.SelectMany(state => state.LastExecutedPayloads));
        return Task.CompletedTask;
    }

    private sealed class StateProvider : IStateDataProvider
    {
        public object GetStateDataByStateMachine(string stateMachineId, AggregateId aggregateId) =>
            new LuaHookStateData(aggregateId);
    }
}
