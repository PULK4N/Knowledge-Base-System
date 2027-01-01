using EventSourcing.Shared.Interfaces;
using EventSourcing.Shared.Models;

namespace HookModule.Domain.Events;

public interface ILuaHookCreated : IEvent;

public sealed record LuaHookCreatedV1(string Name, string EventName, string Script, bool IsEnabled) : ILuaHookCreated
{
    public object Apply(object stateData, EventExecutionInfo eventExecutionInfo)
    {
        var luaHookStateData = (LuaHookStateData)stateData;
        luaHookStateData.IsCreated = true;
        luaHookStateData.Name = Name;
        luaHookStateData.EventName = EventName;
        luaHookStateData.Script = Script;
        luaHookStateData.IsEnabled = IsEnabled;
        return luaHookStateData;
    }
}
