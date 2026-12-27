using EventSourcing.Core;
using EventSourcing.Core.Interfaces;
using EventSourcing.Core.Providers;
using EventSourcing.Persistence.Interfaces;
using EventSourcing.Shared.Interfaces;
using EventSourcing.Shared.Models;
using IdentityModule.Shared;
using Microsoft.Extensions.DependencyInjection;
using ProjectModule.Shared;
using SharedModule.Constants;

namespace ScheduleModule.Domain.Tests;

/// <summary>The schedule stream in memory, behind the real YAML and validators.</summary>
internal sealed class ScheduleTestStream : IEventStoreWithOutbox
{
    public static readonly ScheduleId Id = new(Guid.Parse("10000000-0000-0000-0000-000000000000"));
    public static readonly DateTimeOffset Due = new(2027, 1, 4, 7, 0, 0, TimeSpan.Zero);
    public static readonly ScheduleDefinition Daily = new("Daily check", new ProjectId(Guid.Parse("20000000-0000-0000-0000-000000000000")),
        "0 7 * * *", "UTC", [new([new(new SandboxId(Guid.Parse("30000000-0000-0000-0000-000000000000")),
            new UserId(Guid.Parse("40000000-0000-0000-0000-000000000000")), "Check.", false)], [])]);
    public static readonly ScheduleDefinition Once = Daily with { Cron = string.Empty };

    private static readonly AggregateId StreamId = AggregateId.FromDatabaseGuid(StateDataAggregateIds.Schedules);
    private readonly StateMachineHandler _handler;

    static ScheduleTestStream() =>
        new ServiceCollection().RegisterEventSourcingCore(typeof(ScheduleStateData).Assembly);

    public ScheduleTestStream()
    {
        var definitions = new YamlStateMachineDefinitionProvider(Path.Combine(AppContext.BaseDirectory, "StateMachines"));
        _handler = new StateMachineHandler(new StateCalculator(new OrderNumberHelper(), new StateProvider(),
            new EventValidatorProvider(definitions), definitions), this);
    }

    public List<EventPayload> Written { get; } = [];

    public async Task<ScheduleStateData> Write(params IEvent[] changes) =>
        (ScheduleStateData)(await _handler.ExecuteEvents(changes.Select(change => EventPayload.Create(
            EventExecutor.FromDatabaseGuid(StateDataAggregateIds.AdministratorAccount), StreamId,
            StateMachineIds.Schedules, change)).ToList()))[StreamId].StateData;

    public async Task<ScheduleStateData> Replay() =>
        (ScheduleStateData)(await _handler.GetByAggregateId(StreamId))!.StateData;

    public Task<Dictionary<AggregateId, List<EventPayload>>> GetEvents(List<AggregateId> aggregateIds) =>
        Task.FromResult(aggregateIds.ToDictionary(id => id, _ => Written.ToList()));

    public Task Write(Dictionary<AggregateId, StateInfo> stateInfos)
    {
        Written.AddRange(stateInfos.Values.SelectMany(state => state.LastExecutedPayloads));
        return Task.CompletedTask;
    }

    private sealed class StateProvider : IStateDataProvider
    {
        public object GetStateDataByStateMachine(string stateMachineId, AggregateId aggregateId) =>
            new ScheduleStateData(aggregateId);
    }
}
