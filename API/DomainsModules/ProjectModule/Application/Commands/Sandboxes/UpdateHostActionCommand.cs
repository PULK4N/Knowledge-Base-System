using ActionModule.Shared.Models;
using EventSourcing.Core;
using ProjectModule.Domain.Events;
using ProjectModule.Shared;

namespace ProjectModule.Application.Commands;

public sealed class UpdateHostActionCommand(
    StateMachineHandler stateMachineHandler
) : HostActionDefinitionCommand(stateMachineHandler)
{
    public Guid ActionId { get; set; }

    public override async Task<bool> CanExecute(Executor executor) =>
        ActionId != Guid.Empty && await base.CanExecute(executor);

    protected override async Task<object> ExecuteInternal(Executor executor)
    {
        EnsureValidDefinition();

        await ExecuteProjectEvent(executor, new HostActionUpdatedV2(
            HostActionId.FromDatabaseGuid(ActionId), Name.Trim(), Description, ArgsSchema, LuaScript,
            ProjectPermissionId.FromDatabaseGuid(PermissionId), Weight, Timeout, AutoCompact,
            Interrupt, ToolResponse, ResultMessage
        ));

        return PolicyCommandResult.Ok;
    }
}
