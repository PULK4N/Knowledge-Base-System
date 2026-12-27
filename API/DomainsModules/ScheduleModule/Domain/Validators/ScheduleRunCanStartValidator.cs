using EventSourcing.Shared.Models;
using ScheduleModule.Domain.Events;
using Shared.Interfaces;

namespace ScheduleModule.Domain.Validators;

public sealed class ScheduleRunCanStartValidator : IPreEventValidator
{
    public EventValidationResult Validate(object stateData, EventPayload payload)
    {
        var scheduleStateData = (ScheduleStateData)stateData;
        var started = (ScheduleRunStartedV1)payload.EventData;
        var scheduledJob = scheduleStateData.Jobs.GetValueOrDefault(started.Id);
        var reason = ScheduleRules.ChangeProblem(scheduledJob, started.ExpectedRevision)
            ?? (started.TaskId == default ? "A started run needs a task ID."
                : !started.Manual
                    ? ScheduleRules.DueProblem(scheduledJob!, started.DueAt, started.ProcessedAt, started.NextRun)
                : started.NextRun != scheduledJob!.NextRun ? "A manual run must keep the next scheduled time."
                : null);
        return EventValidationResult.FromPayload(payload, nameof(ScheduleRunCanStartValidator), reason is null, reason);
    }
}
