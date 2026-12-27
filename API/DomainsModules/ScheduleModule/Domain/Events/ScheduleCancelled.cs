using EventSourcing.Shared.Interfaces;
using EventSourcing.Shared.Models;

namespace ScheduleModule.Domain.Events;

public interface IScheduleCancelled : IEvent;

public sealed record ScheduleCancelledV1(ScheduleId Id, uint ExpectedRevision) : IScheduleCancelled
{
    public object Apply(object stateData, EventExecutionInfo eventExecutionInfo)
    {
        var scheduleStateData = (ScheduleStateData)stateData;
        var scheduledJob = scheduleStateData.Jobs[Id];
        scheduledJob.Status = ScheduleStatus.Cancelled;
        scheduledJob.Revision = eventExecutionInfo.OrderNumber;
        scheduledJob.UpdatedAt = eventExecutionInfo.Timestamp;
        return scheduleStateData;
    }
}
