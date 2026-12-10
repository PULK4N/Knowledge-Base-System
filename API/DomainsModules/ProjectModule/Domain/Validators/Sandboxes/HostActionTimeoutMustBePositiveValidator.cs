using EventSourcing.Shared.Models;
using ProjectModule.Domain.Events;
using Shared.Interfaces;

namespace ProjectModule.Domain.Validators;

public sealed class HostActionTimeoutMustBePositiveValidator : IPreEventValidator
{
    public EventValidationResult Validate(object stateData, EventPayload payload)
    {
        var timeout = payload.EventData switch
        {
            HostActionAddedV1 data => data.Timeout,
            HostActionAddedV2 data => data.Timeout,
            HostActionUpdatedV1 data => data.Timeout,
            HostActionUpdatedV2 data => data.Timeout,
            _ => throw new InvalidCastException()
        };
        var valid = timeout > TimeSpan.Zero;

        return EventValidationResult.FromPayload(
            payload,
            nameof(HostActionTimeoutMustBePositiveValidator),
            valid,
            valid ? null : "A host action needs a timeout longer than zero."
        );
    }
}
