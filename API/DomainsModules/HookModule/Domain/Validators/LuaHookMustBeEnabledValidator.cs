using EventSourcing.Shared.Models;
using Shared.Interfaces;

namespace HookModule.Domain.Validators;

public sealed class LuaHookMustBeEnabledValidator : IPreEventValidator
{
    public EventValidationResult Validate(object stateData, EventPayload payload) =>
        EventValidationResult.FromPayload(
            payload, nameof(LuaHookMustBeEnabledValidator), ((LuaHookStateData)stateData).IsEnabled, "The hook is already off.");
}
