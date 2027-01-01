using EventSourcing.Shared.Interfaces;
using EventSourcing.Shared.Models;

namespace HookModule.Domain.Events;

public interface ILuaHookDisabled : IEvent;

public sealed record LuaHookDisabledV1 : ILuaHookDisabled
{
    public object Apply(object stateData, EventExecutionInfo eventExecutionInfo)
    {
        var luaHookStateData = (LuaHookStateData)stateData;
        luaHookStateData.IsEnabled = false;
        return luaHookStateData;
    }
}
