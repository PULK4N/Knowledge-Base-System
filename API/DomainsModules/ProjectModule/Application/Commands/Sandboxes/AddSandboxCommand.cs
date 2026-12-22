using ActionModule.Shared.Models;
using EventSourcing.Core;
using EventSourcing.Shared.Models;
using ProjectModule.Application.Models;
using ProjectModule.Domain.Events;
using ProjectModule.Shared;

namespace ProjectModule.Application.Commands;

public sealed class AddSandboxCommand(
    StateMachineHandler stateMachineHandler
) : SandboxDefinitionCommand(stateMachineHandler)
{
    protected override async Task<object> ExecuteInternal(Executor executor)
    {
        var sandboxId = new SandboxId(DatabaseFriendlyGuidGenerator.NewGuid());

        await ExecuteProjectEvent(executor, new SandboxAddedV2(
            sandboxId, AgentCli, RepositoryPath.Trim()
        ));

        return new SandboxAddedCommandResult(sandboxId.Value);
    }
}
