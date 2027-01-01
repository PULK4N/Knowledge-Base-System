using EventSourcing.Shared.Models;
using Shared.Interfaces;

namespace HookModule.Domain.Validators;

public sealed class LuaHookMustNotExistValidator : IPreEventValidator
{
    public EventValidationResult Validate(object stateData, EventPayload payload) =>
        EventValidationResult.FromPayload(
            payload, nameof(LuaHookMustNotExistValidator), !((LuaHookStateData)stateData).IsCreated, "The hook already exists.");
}
