using EventSourcing.Shared.Models;
using HookModule.Domain.Events;
using Shared.Interfaces;

namespace HookModule.Domain.Validators;

/// <summary>Whether the event exists and the Lua compiles is checked by the commands, which know both.</summary>
public sealed class LuaHookDefinitionValidator : IPreEventValidator
{
    public const int MaxNameLength = 200;

    public EventValidationResult Validate(object stateData, EventPayload payload)
    {
        var (name, eventName, script) = payload.EventData switch
        {
            LuaHookCreatedV1 created => (created.Name, created.EventName, created.Script),
            LuaHookEditedV1 edited => (edited.Name, edited.EventName, edited.Script),
            _ => (string.Empty, string.Empty, string.Empty)
        };
        var reason = string.IsNullOrWhiteSpace(name) ? "Give the hook a name."
            : name.Length > MaxNameLength ? $"The name may have at most {MaxNameLength} characters."
            : string.IsNullOrWhiteSpace(eventName) ? "Choose the event the hook runs on."
            : string.IsNullOrWhiteSpace(script) ? "Write the Lua script."
            : null;
        return EventValidationResult.FromPayload(payload, nameof(LuaHookDefinitionValidator), reason is null, reason);
    }
}
