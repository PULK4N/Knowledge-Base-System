using EventSourcing.Shared.Models;
using HookModule.Domain;

namespace HookModule.Application.DTOs;

public sealed record LuaHookDto(
    Guid Id, string Name, string EventName, string Script, bool IsEnabled, DateTime UpdatedAt,
    string TestEvent, string TestState)
{
    public static LuaHookDto FromState(StateInfo stateInfo)
    {
        var hook = (LuaHookStateData)stateInfo.StateData;
        return new(hook.Id.Value, hook.Name, hook.EventName, hook.Script, hook.IsEnabled, stateInfo.LastUpdateTimestamp,
            hook.TestEvent, hook.TestState);
    }
}
