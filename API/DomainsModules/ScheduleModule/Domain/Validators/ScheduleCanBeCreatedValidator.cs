using EventSourcing.Shared.Models;
using ScheduleModule.Domain.Events;
using Shared.Interfaces;

namespace ScheduleModule.Domain.Validators;

public sealed class ScheduleCanBeCreatedValidator : IPreEventValidator
{
    public EventValidationResult Validate(object stateData, EventPayload payload)
    {
        var scheduleStateData = (ScheduleStateData)stateData;
        var created = (ScheduleCreatedV1)payload.EventData;
        var reason = created.Id == default || scheduleStateData.Jobs.ContainsKey(created.Id)
            ? "Use a new schedule ID."
            : ScheduleRules.DefinitionProblem(created.Definition, created.NextRun);
        return EventValidationResult.FromPayload(payload, nameof(ScheduleCanBeCreatedValidator), reason is null, reason);
    }
}
