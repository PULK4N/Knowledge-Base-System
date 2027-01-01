using EventSourcing.Shared.Models;
using Shared.Interfaces;

namespace HookModule.Domain.Validators;

public sealed class LuaHookMustExistValidator : IPreEventValidator
{
    public EventValidationResult Validate(object stateData, EventPayload payload) =>
        EventValidationResult.FromPayload(
            payload, nameof(LuaHookMustExistValidator), stateData is LuaHookStateData { IsCreated: true, IsDeleted: false }, "The hook does not exist.");
}
