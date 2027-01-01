using EventSourcing.Shared.Interfaces;
using EventSourcing.Shared.Models;

namespace HookModule.Domain.Events;

public interface ILuaHookDeleted : IEvent;

public sealed record LuaHookDeletedV1 : ILuaHookDeleted
{
    public object Apply(object stateData, EventExecutionInfo eventExecutionInfo)
    {
        var luaHookStateData = (LuaHookStateData)stateData;
        luaHookStateData.IsDeleted = true;
        return luaHookStateData;
    }
}
