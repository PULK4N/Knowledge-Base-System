using ActionModule.Shared.Models;
using EventSourcing.Core;
using EventSourcing.Shared.Models;
using ProjectModule.Application.Models;
using ProjectModule.Domain.Events;
using ProjectModule.Shared;

namespace ProjectModule.Application.Commands;

public sealed class AddHostActionCommand(
    StateMachineHandler stateMachineHandler
) : HostActionDefinitionCommand(stateMachineHandler)
{
    protected override async Task<object> ExecuteInternal(Executor executor)
    {
        EnsureValidDefinition();
        var actionId = new HostActionId(DatabaseFriendlyGuidGenerator.NewGuid());

        await ExecuteProjectEvent(executor, new HostActionAddedV2(
            actionId, Name.Trim(), Description, ArgsSchema, LuaScript,
            ProjectPermissionId.FromDatabaseGuid(PermissionId), Weight, Timeout, AutoCompact,
            Interrupt, ToolResponse, ResultMessage
        ));

        return new HostActionAddedCommandResult(actionId.Value);
    }
}
