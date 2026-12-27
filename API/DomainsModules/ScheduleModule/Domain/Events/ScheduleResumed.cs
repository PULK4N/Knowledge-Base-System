using EventSourcing.Shared.Interfaces;
using EventSourcing.Shared.Models;

namespace ScheduleModule.Domain.Events;

public interface IScheduleResumed : IEvent;

public sealed record ScheduleResumedV1(ScheduleId Id, uint ExpectedRevision, DateTimeOffset NextRun) : IScheduleResumed
{
    public object Apply(object stateData, EventExecutionInfo eventExecutionInfo)
    {
        var scheduleStateData = (ScheduleStateData)stateData;
        var scheduledJob = scheduleStateData.Jobs[Id];
        scheduledJob.Status = ScheduleStatus.Enabled;
        scheduledJob.NextRun = NextRun;
        scheduledJob.Revision = eventExecutionInfo.OrderNumber;
        scheduledJob.UpdatedAt = eventExecutionInfo.Timestamp;
        return scheduleStateData;
    }
}
