using ActionModule.Shared.Models;
using EventSourcing.Core;
using EventSourcing.Shared.Interfaces;
using IdentityModule.Shared;

namespace ProjectModule.Application.Commands;

/// <summary>
/// Host actions and sandboxes decide what agents may run on the host, so only the administrator and
/// agents granted <c>sandbox.write</c> change them.
/// </summary>
public abstract class SandboxConfigurationCommand(
    StateMachineHandler stateMachineHandler
) : ExistingProjectCommand(stateMachineHandler)
{
    public override Task<bool> IsAuthorized(Executor executor) =>
        Task.FromResult(executor.Has(Permissions.SandboxWrite));

    /// <summary>Writes the event to the project, linked to the agent's chat unless the change came from a user.</summary>
    protected async Task ExecuteProjectEvent(Executor executor, IEvent eventData) =>
        await ExecuteProjectEvent(executor, eventData, await ResolveMemoryAggregateId());
}
