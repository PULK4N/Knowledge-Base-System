using EventSourcing.Shared.Models;
using ProjectModule.Domain.Events;
using Shared.Interfaces;

namespace ProjectModule.Domain.Validators;

public sealed class HostActionMustExistValidator : IPreEventValidator
{
    public EventValidationResult Validate(object stateData, EventPayload payload)
    {
        var actionId = payload.EventData switch
        {
            HostActionUpdatedV1 data => data.ActionId,
            HostActionUpdatedV2 data => data.ActionId,
            HostActionRemovedV1 data => data.ActionId,
            _ => throw new InvalidCastException()
        };
        var exists = ((ProjectStateData)stateData).HostActions.ContainsKey(actionId);

        return EventValidationResult.FromPayload(
            payload,
            nameof(HostActionMustExistValidator),
            exists,
            exists ? null : $"Host action '{actionId.Value}' does not exist."
        );
    }
}
