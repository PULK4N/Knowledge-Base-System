using EventSourcing.Shared.Models;
using ScheduleModule.Domain.Events;
using Shared.Interfaces;

namespace ScheduleModule.Domain.Validators;

public sealed class ScheduleCanBeCancelledValidator : IPreEventValidator
{
    public EventValidationResult Validate(object stateData, EventPayload payload)
    {
        var scheduleStateData = (ScheduleStateData)stateData;
        var cancelled = (ScheduleCancelledV1)payload.EventData;
        var reason = ScheduleRules.ChangeProblem(
            scheduleStateData.Jobs.GetValueOrDefault(cancelled.Id), cancelled.ExpectedRevision);
        return EventValidationResult.FromPayload(payload, nameof(ScheduleCanBeCancelledValidator), reason is null, reason);
    }
}
