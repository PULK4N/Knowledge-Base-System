using EventSourcing.Shared.Interfaces;
using EventSourcing.Shared.Models;
using TaskModule.Shared;

namespace ScheduleModule.Domain.Events;

public interface IScheduleRunStarted : IEvent;

public sealed record ScheduleRunStartedV1(
    ScheduleId Id, uint ExpectedRevision, DateTimeOffset DueAt, DateTimeOffset ProcessedAt, bool Manual,
    TaskId TaskId, DateTimeOffset NextRun) : IScheduleRunStarted
{
    public object Apply(object stateData, EventExecutionInfo eventExecutionInfo)
    {
        var scheduleStateData = (ScheduleStateData)stateData;
        var scheduledJob = scheduleStateData.Jobs[Id];
        scheduledJob.History.Add(new ScheduleOccurrence(DueAt, ProcessedAt, Manual, TaskId, string.Empty));
        scheduledJob.LastTaskId = TaskId;
        scheduledJob.NextRun = NextRun;
        scheduledJob.Revision = eventExecutionInfo.OrderNumber;
        scheduledJob.UpdatedAt = eventExecutionInfo.Timestamp;
        return scheduleStateData;
    }
}
