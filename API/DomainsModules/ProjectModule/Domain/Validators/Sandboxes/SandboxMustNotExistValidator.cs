using EventSourcing.Shared.Models;
using ProjectModule.Domain.Events;
using Shared.Interfaces;

namespace ProjectModule.Domain.Validators;

public sealed class SandboxMustNotExistValidator : IPreEventValidator
{
    public EventValidationResult Validate(object stateData, EventPayload payload)
    {
        var sandboxId = payload.EventData switch
        {
            SandboxAddedV1 data => data.SandboxId,
            SandboxAddedV2 data => data.SandboxId,
            _ => throw new InvalidCastException()
        };
        var exists = ((ProjectStateData)stateData).Sandboxes.ContainsKey(sandboxId);

        return EventValidationResult.FromPayload(
            payload,
            nameof(SandboxMustNotExistValidator),
            !exists,
            exists ? $"Sandbox '{sandboxId.Value}' already exists." : null
        );
    }
}
