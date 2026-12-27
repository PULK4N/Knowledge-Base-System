using EventSourcing.Shared.Models;
using ScheduleModule.Domain.Events;
using Shared.Interfaces;

namespace ScheduleModule.Domain.Validators;

public sealed class ScheduleRunCanBeSkippedValidator : IPreEventValidator
{
    public EventValidationResult Validate(object stateData, EventPayload payload)
    {
        var scheduleStateData = (ScheduleStateData)stateData;
        var skipped = (ScheduleRunSkippedV1)payload.EventData;
        var scheduledJob = scheduleStateData.Jobs.GetValueOrDefault(skipped.Id);
        var reason = ScheduleRules.ChangeProblem(scheduledJob, skipped.ExpectedRevision)
            ?? (string.IsNullOrWhiteSpace(skipped.SkipReason)
                ? "Give a reason for skipping this run."
                : ScheduleRules.DueProblem(scheduledJob!, skipped.DueAt, skipped.ProcessedAt, skipped.NextRun));
        return EventValidationResult.FromPayload(payload, nameof(ScheduleRunCanBeSkippedValidator), reason is null, reason);
    }
}
