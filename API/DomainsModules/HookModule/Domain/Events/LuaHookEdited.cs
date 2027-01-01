using EventSourcing.Shared.Interfaces;
using EventSourcing.Shared.Models;

namespace HookModule.Domain.Events;

public interface ILuaHookEdited : IEvent;

public sealed record LuaHookEditedV1(string Name, string EventName, string Script) : ILuaHookEdited
{
    public object Apply(object stateData, EventExecutionInfo eventExecutionInfo)
    {
        var luaHookStateData = (LuaHookStateData)stateData;
        luaHookStateData.Name = Name;
        luaHookStateData.EventName = EventName;
        luaHookStateData.Script = Script;
        return luaHookStateData;
    }
}
