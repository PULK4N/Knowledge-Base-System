using EventSourcing.Shared.Interfaces;
using EventSourcing.Shared.Models;

namespace ScheduleModule.Domain.Events;

public interface IScheduleRunSkipped : IEvent;

public sealed record ScheduleRunSkippedV1(
    ScheduleId Id, uint ExpectedRevision, DateTimeOffset DueAt, DateTimeOffset ProcessedAt,
    string SkipReason, DateTimeOffset NextRun) : IScheduleRunSkipped
{
    public object Apply(object stateData, EventExecutionInfo eventExecutionInfo)
    {
        var scheduleStateData = (ScheduleStateData)stateData;
        var scheduledJob = scheduleStateData.Jobs[Id];
        scheduledJob.History.Add(new ScheduleOccurrence(DueAt, ProcessedAt, false, default, SkipReason));
        scheduledJob.NextRun = NextRun;
        scheduledJob.Revision = eventExecutionInfo.OrderNumber;
        scheduledJob.UpdatedAt = eventExecutionInfo.Timestamp;
        return scheduleStateData;
    }
}
