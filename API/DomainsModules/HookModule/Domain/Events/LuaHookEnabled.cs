using EventSourcing.Shared.Interfaces;
using EventSourcing.Shared.Models;

namespace HookModule.Domain.Events;

public interface ILuaHookEnabled : IEvent;

public sealed record LuaHookEnabledV1 : ILuaHookEnabled
{
    public object Apply(object stateData, EventExecutionInfo eventExecutionInfo)
    {
        var luaHookStateData = (LuaHookStateData)stateData;
        luaHookStateData.IsEnabled = true;
        return luaHookStateData;
    }
}
