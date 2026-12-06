using EventSourcing.Shared.Models;
using Shared.Interfaces;

namespace SandboxModule.Domain.Validators;

public sealed class SandboxMessageMustNotExistValidator : IPreEventValidator
{
    public EventValidationResult Validate(object stateData, EventPayload payload)
    {
        var exists = ((SandboxMessageStateData)stateData).IsCreated;

        return EventValidationResult.FromPayload(
            payload,
            nameof(SandboxMessageMustNotExistValidator),
            !exists,
            exists ? "The message already exists." : null
        );
    }
}
