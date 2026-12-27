using EventSourcing.Shared.Interfaces;
using EventSourcing.Shared.Models;

namespace ScheduleModule.Domain.Events;

public interface IScheduleEdited : IEvent;

public sealed record ScheduleEditedV1(
    ScheduleId Id, uint ExpectedRevision, ScheduleDefinition Definition, DateTimeOffset NextRun) : IScheduleEdited
{
    public object Apply(object stateData, EventExecutionInfo eventExecutionInfo)
    {
        var scheduleStateData = (ScheduleStateData)stateData;
        var scheduledJob = scheduleStateData.Jobs[Id];
        scheduledJob.Definition = Definition;
        scheduledJob.NextRun = NextRun;
        scheduledJob.Revision = eventExecutionInfo.OrderNumber;
        scheduledJob.UpdatedAt = eventExecutionInfo.Timestamp;
        return scheduleStateData;
    }
}
