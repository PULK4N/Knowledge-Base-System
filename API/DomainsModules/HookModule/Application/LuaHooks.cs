using ActionModule.Shared.Models;
using EventSourcing.Core;
using EventSourcing.Shared.Interfaces;
using EventSourcing.Shared.Models;
using HookModule.Application.DTOs;
using HookModule.Application.Running;
using HookModule.Domain;
using SharedModule.Constants;

namespace HookModule.Application;

/// <summary>Reads and writes single hooks by replaying their own events.</summary>
public sealed class LuaHooks(StateMachineHandler handler, EventCatalog events)
{
    public static Task<bool> CanManage(Executor executor) => Task.FromResult(executor.IsAdministrator);

    /// <summary>Null when the hook never existed or was deleted.</summary>
    public async Task<StateInfo?> Find(Guid id)
    {
        var stateInfo = await handler.GetByAggregateId(AggregateId.FromDatabaseGuid(id));
        return stateInfo?.StateData is LuaHookStateData { IsCreated: true, IsDeleted: false } ? stateInfo : null;
    }

    public async Task<LuaHookDto> Get(Guid id) =>
        LuaHookDto.FromState(await Find(id) ?? throw new KeyNotFoundException("Hook not found."));

    public async Task<LuaHookDto> Save(Executor executor, AggregateId id, IEvent change) =>
        LuaHookDto.FromState(await handler.ExecuteEvents(
            EventPayload.Create(executor.Id, id, StateMachineIds.Hooks, change)));

    public void CheckDefinition(string eventName, string script)
    {
        if (!events.Exists(eventName))
            throw new InvalidOperationException($"There is no event or event family named '{eventName}'.");
        if (LuaHookRunner.Problem(script) is { } problem)
            throw new InvalidOperationException(problem);
    }
}
