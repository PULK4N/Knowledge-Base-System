using ActionModule.Shared.Models;
using EventSourcing.Core;
using ProjectModule.Domain.Events;
using ProjectModule.Shared;

namespace ProjectModule.Application.Commands;

public sealed class RemoveHostActionCommand(
    StateMachineHandler stateMachineHandler
) : SandboxConfigurationCommand(stateMachineHandler)
{
    public Guid ActionId { get; set; }

    public override Task<bool> CanExecute(Executor executor) =>
        Task.FromResult(ProjectId != Guid.Empty && ActionId != Guid.Empty);

    protected override async Task<object> ExecuteInternal(Executor executor)
    {
        await ExecuteProjectEvent(executor, new HostActionRemovedV1(HostActionId.FromDatabaseGuid(ActionId)));
        return PolicyCommandResult.Ok;
    }
}
