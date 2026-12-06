using EventSourcing.Shared.Models;
using Shared.Interfaces;

namespace SandboxModule.Domain.Validators;

public sealed class HostActionRequestMustNotExistValidator : IPreEventValidator
{
    public EventValidationResult Validate(object stateData, EventPayload payload)
    {
        var exists = ((HostActionRequestStateData)stateData).IsCreated;

        return EventValidationResult.FromPayload(
            payload,
            nameof(HostActionRequestMustNotExistValidator),
            !exists,
            exists ? "The host action request already exists." : null
        );
    }
}
