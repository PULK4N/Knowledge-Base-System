using ActionModule.Shared.Models;
using EventSourcing.Core;
using ProjectModule.Domain.Events;

namespace ProjectModule.Application.Commands;

public sealed class SetSandboxAutoCreateCommand(
    StateMachineHandler stateMachineHandler
) : SandboxConfigurationCommand(stateMachineHandler)
{
    public bool Enabled { get; set; }

    protected override async Task<object> ExecuteInternal(Executor executor)
    {
        await ExecuteProjectEvent(executor, new SandboxAutoCreateSetV1(Enabled));
        return PolicyCommandResult.Ok;
    }
}
