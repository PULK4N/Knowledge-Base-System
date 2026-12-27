using ActionModule.Shared.Models;
using EventSourcing.Core;
using EventSourcing.Shared.Interfaces;
using EventSourcing.Shared.Models;
using ScheduleModule.Domain;
using SharedModule.Constants;

namespace ScheduleModule.Application;

public sealed class Schedules(StateMachineHandler handler)
{
    private static readonly AggregateId StreamId = AggregateId.FromDatabaseGuid(StateDataAggregateIds.Schedules);

    public static Task<bool> CanManage(Executor executor) =>
        Task.FromResult(executor.IsAdministrator && executor.SandboxSession is null);

    public static EventPayload Payload(EventExecutor executor, IEvent change) =>
        EventPayload.Create(executor, StreamId, StateMachineIds.Schedules, change);

    public async Task<ScheduleStateData> Read() =>
        (await handler.GetByAggregateId(StreamId))?.StateData as ScheduleStateData ?? new ScheduleStateData(StreamId);

    public async Task<ScheduledJob> Get(Guid id) =>
        (await Read()).Jobs.GetValueOrDefault(new ScheduleId(id))
        ?? throw new KeyNotFoundException("Schedule not found.");

    public async Task<ScheduledJob> Save(EventExecutor executor, ScheduleId id, IEvent change)
    {
        var result = await handler.ExecuteEvents(Payload(executor, change));
        return ((ScheduleStateData)result.StateData).Jobs[id];
    }
}
