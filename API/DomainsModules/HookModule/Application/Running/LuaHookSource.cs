using EventSourcing.Core;
using EventSourcing.Persistence.Interfaces;
using EventSourcing.Shared.Interfaces;
using EventSourcing.Shared.Models;
using HookModule.Application.DTOs;
using HookModule.Application.Persistence;
using HookModule.Domain;
using SharedModule.DistributedMessaging.Hooks;

namespace HookModule.Application.Running;

/// <summary>The hooks administrators wrote, next to the C# hooks the state machine YAML selects.</summary>
public sealed class LuaHookSource(
    ILuaHookListRepository list,
    LuaHooks hooks,
    EventCatalog events,
    IEventStore eventStore,
    StateCalculator calculator,
    LuaHookRunner runner) : IHookSource
{
    public const string NamePrefix = "LuaHook:";

    /// <summary>Read once per publisher cycle, not once per event.</summary>
    private List<LuaHookListItemDto>? _enabled;

    public async Task<List<string>> GetHookNames(EventExecutionInfo info, CancellationToken cancellationToken)
    {
        _enabled ??= (await list.List(cancellationToken)).Where(hook => hook.IsEnabled).ToList();
        return _enabled
            .Where(hook => events.Matches(hook.EventName, info.EventName))
            .Select(hook => NamePrefix + hook.Id)
            .ToList();
    }

    /// <summary>Reads the hook from its events, so a retry always runs the last saved script.</summary>
    public async Task<IEventHook?> Find(
        string hookName, EventPayload payload, CancellationToken cancellationToken)
    {
        if (!hookName.StartsWith(NamePrefix, StringComparison.Ordinal)
            || !Guid.TryParse(hookName[NamePrefix.Length..], out var id))
            return null;

        return (await hooks.Find(id))?.StateData is LuaHookStateData { IsEnabled: true } hook
               && events.Matches(hook.EventName, payload.EventExecutionInfo.EventName)
            ? new LuaEventHook(hook, eventStore, calculator, runner)
            : null;
    }
}
