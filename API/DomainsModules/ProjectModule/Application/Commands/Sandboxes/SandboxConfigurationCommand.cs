using ActionModule.Shared.Models;
using EventSourcing.Core;
using EventSourcing.Shared.Interfaces;
using EventSourcing.Shared.Models;
using StateMachineIds = SharedModule.Constants.StateMachineIds;

namespace ProjectModule.Application.Commands;

/// <summary>
/// Host actions and sandboxes decide what agents may run on the host, so only the administrator
/// changes them, over REST.
/// </summary>
public abstract class SandboxConfigurationCommand(
    StateMachineHandler stateMachineHandler
) : ExistingProjectCommand(stateMachineHandler)
{
    public override Task<bool> IsAuthorized(Executor executor) =>
        Task.FromResult(executor.IsAdministrator);

    protected Task ExecuteProjectEvent(Executor executor, IEvent eventData) =>
        ExecuteEvents([
            CreatePayload(executor, AggregateId.FromDatabaseGuid(ProjectId), StateMachineIds.Project, eventData)
        ]);
}
