using EventSourcing.Shared.Models;
using SettingsModule.Domain.Events;
using SettingsModule.Shared;
using Shared.Interfaces;

namespace SettingsModule.Domain.Validators;

public sealed class HostActionWaitSettingsValidValidator : IPreEventValidator
{
    public EventValidationResult Validate(object stateData, EventPayload payload)
    {
        var minutes = ((HostActionWaitSettingsUpdatedV1)payload.EventData).DefaultWaitMinutes;
        var valid = minutes is >= HostActionWaitLimits.MinMinutes and <= HostActionWaitLimits.MaxMinutes;
        return EventValidationResult.FromPayload(payload, nameof(HostActionWaitSettingsValidValidator), valid,
            valid
                ? null
                : $"Default wait time must be {HostActionWaitLimits.MinMinutes} to {HostActionWaitLimits.MaxMinutes} minutes.");
    }
}
