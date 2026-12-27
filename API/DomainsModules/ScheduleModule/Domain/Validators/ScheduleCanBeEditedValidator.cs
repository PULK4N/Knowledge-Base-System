using EventSourcing.Shared.Models;
using ScheduleModule.Domain.Events;
using Shared.Interfaces;

namespace ScheduleModule.Domain.Validators;

public sealed class ScheduleCanBeEditedValidator : IPreEventValidator
{
    public EventValidationResult Validate(object stateData, EventPayload payload)
    {
        var scheduleStateData = (ScheduleStateData)stateData;
        var edited = (ScheduleEditedV1)payload.EventData;
        var scheduledJob = scheduleStateData.Jobs.GetValueOrDefault(edited.Id);
        var reason = ScheduleRules.ChangeProblem(scheduledJob, edited.ExpectedRevision)
            ?? (scheduledJob!.Definition.ProjectId != edited.Definition.ProjectId
                ? "A schedule cannot move between projects."
                : ScheduleRules.DefinitionProblem(edited.Definition, edited.NextRun));
        return EventValidationResult.FromPayload(payload, nameof(ScheduleCanBeEditedValidator), reason is null, reason);
    }
}
