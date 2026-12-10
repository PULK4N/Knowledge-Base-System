using EventSourcing.Shared.Models;
using ProjectModule.Domain.Events;
using Shared.Interfaces;

namespace ProjectModule.Domain.Validators;

public sealed class HostActionMustNotExistValidator : IPreEventValidator
{
    public EventValidationResult Validate(object stateData, EventPayload payload)
    {
        var actionId = payload.EventData switch
        {
            HostActionAddedV1 data => data.ActionId,
            HostActionAddedV2 data => data.ActionId,
            _ => throw new InvalidCastException()
        };
        var exists = ((ProjectStateData)stateData).HostActions.ContainsKey(actionId);

        return EventValidationResult.FromPayload(
            payload,
            nameof(HostActionMustNotExistValidator),
            !exists,
            exists ? $"Host action '{actionId.Value}' already exists." : null
        );
    }
}
