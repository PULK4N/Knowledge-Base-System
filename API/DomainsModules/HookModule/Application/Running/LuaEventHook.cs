using EventSourcing.Core;
using EventSourcing.Persistence.Interfaces;
using EventSourcing.Shared.Interfaces;
using EventSourcing.Shared.Models;
using HookModule.Domain;

namespace HookModule.Application.Running;

/// <summary>One saved Lua hook, run for one event with the aggregate's state right after that event.</summary>
internal sealed class LuaEventHook(
    LuaHookStateData hook,
    IEventStore eventStore,
    StateCalculator calculator,
    LuaHookRunner runner) : IEventHook
{
    public async Task Execute(EventPayload payload, CancellationToken cancellationToken = default)
    {
        var state = await StateAfter(payload.EventExecutionInfo);
        var result = await runner.Run(
            hook.Name, hook.Script, HookJson.Event(payload), HookJson.Value(state), cancellationToken);
        if (!result.Succeeded)
            throw new LuaHookFailedException(hook, payload.EventExecutionInfo, result.Error!);
    }

    private async Task<object> StateAfter(EventExecutionInfo info)
    {
        var history = (await eventStore.GetEvents([ info.AggregateId ]))[info.AggregateId];
        return calculator.Calculate(
            history.Where(past => past.EventExecutionInfo.OrderNumber <= info.OrderNumber).ToList(), []).StateData;
    }
}
