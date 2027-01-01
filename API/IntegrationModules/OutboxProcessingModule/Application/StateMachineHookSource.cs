using Microsoft.Extensions.DependencyInjection;
using EventSourcing.Core.Interfaces;
using EventSourcing.Shared.Interfaces;
using EventSourcing.Shared.Models;
using SharedModule.DistributedMessaging.Hooks;

namespace OutboxProcessingModule.Application;

/// <summary>The C# hooks the state machine YAML selects, named by their class.</summary>
public sealed class StateMachineHookSource(
    IStateMachineDefinitionProvider _definitions,
    IServiceProvider _services
) : IHookSource
{
    public Task<List<string>> GetHookNames(EventExecutionInfo info, CancellationToken cancellationToken)
    {
        _definitions.Get(info.StateMachineId).Events.TryGetValue(info.EventName, out var eventDefinition);
        return Task.FromResult(eventDefinition?.Hooks.ToList() ?? []);
    }

    public async Task<IEventHook?> Find(
        string hookName, EventPayload payload, CancellationToken cancellationToken)
    {
        // Resolved only when a hook runs, so publishing never builds the hook classes.
        var provider = _services.GetRequiredService<IEventHookProvider>();
        var hooks = await provider.GetHooks(payload, cancellationToken);
        return hooks.FirstOrDefault(hook => hook.GetType().Name == hookName);
    }
}
