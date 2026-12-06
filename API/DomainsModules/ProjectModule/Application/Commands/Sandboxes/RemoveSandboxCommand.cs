using ActionModule.Shared.Models;
using EventSourcing.Core;
using ProjectModule.Domain.Events;

namespace ProjectModule.Application.Commands;

public sealed class RemoveSandboxCommand(
    StateMachineHandler stateMachineHandler
) : SandboxConfigurationCommand(stateMachineHandler)
{
    public Guid SandboxId { get; set; }

    public override Task<bool> CanExecute(Executor executor) =>
        Task.FromResult(ProjectId != Guid.Empty && SandboxId != Guid.Empty);

    protected override async Task<object> ExecuteInternal(Executor executor)
    {
        await ExecuteProjectEvent(executor, new SandboxRemovedV1(Shared.SandboxId.FromDatabaseGuid(SandboxId)));
        return PolicyCommandResult.Ok;
    }
}
