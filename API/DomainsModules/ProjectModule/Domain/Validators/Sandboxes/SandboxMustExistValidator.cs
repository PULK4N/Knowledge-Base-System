using EventSourcing.Shared.Models;
using ProjectModule.Domain.Events;
using Shared.Interfaces;

namespace ProjectModule.Domain.Validators;

public sealed class SandboxMustExistValidator : IPreEventValidator
{
    public EventValidationResult Validate(object stateData, EventPayload payload)
    {
        var sandboxId = payload.EventData switch
        {
            SandboxUpdatedV1 data => data.SandboxId,
            SandboxUpdatedV2 data => data.SandboxId,
            SandboxRemovedV1 data => data.SandboxId,
            _ => throw new InvalidCastException()
        };
        var exists = ((ProjectStateData)stateData).Sandboxes.ContainsKey(sandboxId);

        return EventValidationResult.FromPayload(
            payload,
            nameof(SandboxMustExistValidator),
            exists,
            exists ? null : $"Sandbox '{sandboxId.Value}' does not exist."
        );
    }
}
