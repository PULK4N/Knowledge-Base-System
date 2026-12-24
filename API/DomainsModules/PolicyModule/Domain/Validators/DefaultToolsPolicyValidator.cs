using EventSourcing.Shared.Models;
using PolicyModule.Domain.Events;
using Shared.Interfaces;

namespace PolicyModule.Domain.Validators;

public sealed class DefaultToolsPolicyValidator : IPreEventValidator
{
    public EventValidationResult Validate(object stateData, EventPayload payload)
    {
        var error = ToolsPolicyTemplate.Error(((DefaultToolsPolicyUpdatedV1)payload.EventData).Template);
        return EventValidationResult.FromPayload(payload, nameof(DefaultToolsPolicyValidator), error is null, error);
    }
}
