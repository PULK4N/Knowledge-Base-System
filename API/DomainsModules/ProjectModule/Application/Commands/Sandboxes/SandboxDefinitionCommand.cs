using ActionModule.Shared.Models;
using EventSourcing.Core;
using EventSourcing.Shared.Models;
using IdentityModule.Domain;
using ProjectModule.Shared;

namespace ProjectModule.Application.Commands;

/// <summary>The fields of a sandbox, shared by adding and updating one.</summary>
public abstract class SandboxDefinitionCommand(
    StateMachineHandler stateMachineHandler
) : SandboxConfigurationCommand(stateMachineHandler)
{
    private readonly StateMachineHandler _stateMachineHandler = stateMachineHandler;

    public Guid AgentId { get; set; }
    public AgentCli AgentCli { get; set; }
    public string RepositoryPath { get; set; } = string.Empty;

    /// <summary>The sandbox runs as this account, so it must be an existing, active agent.</summary>
    public override async Task<bool> CanExecute(Executor executor) =>
        ProjectId != Guid.Empty
        && AgentId != Guid.Empty
        && (await _stateMachineHandler.GetByAggregateId(AggregateId.FromDatabaseGuid(AgentId)))?.StateData
            is AccountStateData { IsCreated: true, IsDeleted: false, IsAgent: true };
}
