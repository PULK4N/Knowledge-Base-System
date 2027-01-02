using EventSourcing.Shared.Interfaces;
using EventSourcing.Shared.Models;

namespace HookModule.Domain.Events;

public interface ILuaHookTestDataSaved : IEvent;

/// <param name="TestEvent">JSON text, kept as the administrator wrote it.</param>
/// <param name="TestState">JSON text, kept as the administrator wrote it.</param>
public sealed record LuaHookTestDataSavedV1(string TestEvent, string TestState) : ILuaHookTestDataSaved
{
    public object Apply(object stateData, EventExecutionInfo eventExecutionInfo)
    {
        var luaHookStateData = (LuaHookStateData)stateData;
        luaHookStateData.TestEvent = TestEvent;
        luaHookStateData.TestState = TestState;
        return luaHookStateData;
    }
}
