using ActionModule.Shared.Models;
using EventSourcing.Core;
using EventSourcing.Shared.Models;
using IdentityModule.Domain;
using IdentityModule.Shared;
using ProjectModule.Domain.Events;

namespace ProjectModule.Application.Commands;

public sealed class CreateSandboxConfigurationCommand(StateMachineHandler handler)
    : SandboxConfigurationCommand(handler)
{
    private readonly StateMachineHandler _handler = handler;

    public Guid CoordinatorAgentId { get; set; }

    public override async Task<bool> CanExecute(Executor executor) =>
        await base.CanExecute(executor) && CoordinatorAgentId != Guid.Empty &&
        (await _handler.GetByAggregateId(AggregateId.FromDatabaseGuid(CoordinatorAgentId)))?.StateData
            is AccountStateData { IsCreated: true, IsDeleted: false, IsAgent: true };

    protected override async Task<object> ExecuteInternal(Executor executor)
    {
        await ExecuteProjectEvent(executor, new SandboxConfigurationCreatedV1(new UserId(CoordinatorAgentId)));
        return PolicyCommandResult.Ok;
    }
}
