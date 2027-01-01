using EventSourcing.Shared.Models;
using Shared.Interfaces;

namespace HookModule.Domain.Validators;

public sealed class LuaHookMustBeDisabledValidator : IPreEventValidator
{
    public EventValidationResult Validate(object stateData, EventPayload payload) =>
        EventValidationResult.FromPayload(
            payload, nameof(LuaHookMustBeDisabledValidator), !((LuaHookStateData)stateData).IsEnabled, "The hook is already on.");
}
