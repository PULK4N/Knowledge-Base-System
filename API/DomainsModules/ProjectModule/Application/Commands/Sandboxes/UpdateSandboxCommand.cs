using ActionModule.Shared.Models;
using EventSourcing.Core;
using IdentityModule.Shared;
using ProjectModule.Domain.Events;
using ProjectModule.Shared;

namespace ProjectModule.Application.Commands;

public sealed class UpdateSandboxCommand(
    StateMachineHandler stateMachineHandler
) : SandboxDefinitionCommand(stateMachineHandler)
{
    public Guid SandboxId { get; set; }

    public override async Task<bool> CanExecute(Executor executor) =>
        SandboxId != Guid.Empty && await base.CanExecute(executor);

    protected override async Task<object> ExecuteInternal(Executor executor)
    {
        await ExecuteProjectEvent(executor, new SandboxUpdatedV1(
            Shared.SandboxId.FromDatabaseGuid(SandboxId), UserId.FromDatabaseGuid(AgentId), AgentCli,
            RepositoryPath.Trim()
        ));

        return PolicyCommandResult.Ok;
    }
}
