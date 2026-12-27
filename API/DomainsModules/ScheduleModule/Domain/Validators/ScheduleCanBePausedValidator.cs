using EventSourcing.Shared.Models;
using ScheduleModule.Domain.Events;
using Shared.Interfaces;

namespace ScheduleModule.Domain.Validators;

public sealed class ScheduleCanBePausedValidator : IPreEventValidator
{
    public EventValidationResult Validate(object stateData, EventPayload payload)
    {
        var scheduleStateData = (ScheduleStateData)stateData;
        var paused = (SchedulePausedV1)payload.EventData;
        var scheduledJob = scheduleStateData.Jobs.GetValueOrDefault(paused.Id);
        var reason = ScheduleRules.ChangeProblem(scheduledJob, paused.ExpectedRevision)
            ?? (scheduledJob!.Status != ScheduleStatus.Enabled ? "This schedule is already paused." : null);
        return EventValidationResult.FromPayload(payload, nameof(ScheduleCanBePausedValidator), reason is null, reason);
    }
}
