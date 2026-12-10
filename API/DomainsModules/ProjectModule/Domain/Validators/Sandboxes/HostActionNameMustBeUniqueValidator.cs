using EventSourcing.Shared.Models;
using ProjectModule.Domain.Events;
using Shared.Interfaces;

namespace ProjectModule.Domain.Validators;

public sealed class HostActionNameMustBeUniqueValidator : IPreEventValidator
{
    public EventValidationResult Validate(object stateData, EventPayload payload)
    {
        var (actionId, name) = payload.EventData switch
        {
            HostActionAddedV1 data => (data.ActionId, data.Name),
            HostActionAddedV2 data => (data.ActionId, data.Name),
            HostActionUpdatedV1 data => (data.ActionId, data.Name),
            HostActionUpdatedV2 data => (data.ActionId, data.Name),
            _ => throw new InvalidCastException()
        };
        var taken = ((ProjectStateData)stateData).HostActions.Values
            .Any(action => action.Id != actionId && action.Name == name);

        return EventValidationResult.FromPayload(
            payload,
            nameof(HostActionNameMustBeUniqueValidator),
            !taken,
            taken ? $"The project already has the host action '{name}'." : null
        );
    }
}
