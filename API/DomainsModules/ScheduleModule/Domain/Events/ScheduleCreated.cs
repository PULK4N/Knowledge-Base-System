using EventSourcing.Shared.Interfaces;
using EventSourcing.Shared.Models;

namespace ScheduleModule.Domain.Events;

public interface IScheduleCreated : IEvent;

public sealed record ScheduleCreatedV1(ScheduleId Id, ScheduleDefinition Definition, DateTimeOffset NextRun) : IScheduleCreated
{
    public object Apply(object stateData, EventExecutionInfo eventExecutionInfo)
    {
        var scheduleStateData = (ScheduleStateData)stateData;
        scheduleStateData.Jobs.Add(Id, new ScheduledJob
        {
            Id = Id,
            Definition = Definition,
            NextRun = NextRun,
            Revision = eventExecutionInfo.OrderNumber,
            UpdatedAt = eventExecutionInfo.Timestamp
        });
        return scheduleStateData;
    }
}
