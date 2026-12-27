using EventSourcing.Shared.Models;
using ScheduleModule.Domain.Events;
using Shared.Interfaces;

namespace ScheduleModule.Domain.Validators;

public sealed class ScheduleCanBeFinishedValidator : IPreEventValidator
{
    public EventValidationResult Validate(object stateData, EventPayload payload)
    {
        var scheduleStateData = (ScheduleStateData)stateData;
        var finished = (ScheduleFinishedV1)payload.EventData;
        var scheduledJob = scheduleStateData.Jobs.GetValueOrDefault(finished.Id);
        var reason = scheduledJob is { Status: ScheduleStatus.Enabled, Definition.Cron.Length: 0 } &&
            scheduledJob.History.LastOrDefault() is { Manual: false }
                ? null
                : "Only a one-time schedule finishes, after its scheduled run.";
        return EventValidationResult.FromPayload(payload, nameof(ScheduleCanBeFinishedValidator), reason is null, reason);
    }
}
