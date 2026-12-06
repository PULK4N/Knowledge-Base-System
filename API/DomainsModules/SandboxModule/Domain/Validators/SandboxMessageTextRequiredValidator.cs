using EventSourcing.Shared.Models;
using SandboxModule.Domain.Events;
using Shared.Interfaces;

namespace SandboxModule.Domain.Validators;

public sealed class SandboxMessageTextRequiredValidator : IPreEventValidator
{
    public EventValidationResult Validate(object stateData, EventPayload payload)
    {
        var text = payload.EventData switch
        {
            SandboxMessageSentV1 data => data.Text,
            _ => throw new InvalidCastException()
        };
        var valid = !string.IsNullOrWhiteSpace(text);

        return EventValidationResult.FromPayload(
            payload,
            nameof(SandboxMessageTextRequiredValidator),
            valid,
            valid ? null : "A message needs text."
        );
    }
}
