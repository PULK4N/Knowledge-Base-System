using EventSourcing.Shared.Models;
using ScheduleModule.Domain.Events;
using Shared.Interfaces;

namespace ScheduleModule.Domain.Validators;

public sealed class ScheduleCanBeResumedValidator : IPreEventValidator
{
    public EventValidationResult Validate(object stateData, EventPayload payload)
    {
        var scheduleStateData = (ScheduleStateData)stateData;
        var resumed = (ScheduleResumedV1)payload.EventData;
        var scheduledJob = scheduleStateData.Jobs.GetValueOrDefault(resumed.Id);
        var reason = ScheduleRules.ChangeProblem(scheduledJob, resumed.ExpectedRevision)
            ?? (scheduledJob!.Status != ScheduleStatus.Paused ? "This schedule is not paused."
                : resumed.NextRun == default ? "A schedule needs a due time."
                : null);
        return EventValidationResult.FromPayload(payload, nameof(ScheduleCanBeResumedValidator), reason is null, reason);
    }
}
