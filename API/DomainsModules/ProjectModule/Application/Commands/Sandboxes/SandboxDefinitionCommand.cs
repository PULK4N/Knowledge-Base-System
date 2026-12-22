using ActionModule.Shared.Models;
using EventSourcing.Core;
using EventSourcing.Shared.Models;
using ProjectModule.Shared;

namespace ProjectModule.Application.Commands;

/// <summary>The fields of a sandbox, shared by adding and updating one.</summary>
public abstract class SandboxDefinitionCommand(
    StateMachineHandler stateMachineHandler
) : SandboxConfigurationCommand(stateMachineHandler)
{
    private readonly StateMachineHandler _stateMachineHandler = stateMachineHandler;

    /// <summary>Legacy callers can only echo the project coordinator.</summary>
    public Guid AgentId { get; set; }
    public AgentCli AgentCli { get; set; }
    public string RepositoryPath { get; set; } = string.Empty;

    public override async Task<bool> CanExecute(Executor executor)
    {
        if (!await base.CanExecute(executor) || string.IsNullOrWhiteSpace(RepositoryPath))
            return false;
        var project = await _stateMachineHandler.GetByAggregateId(AggregateId.FromDatabaseGuid(ProjectId));
        return project?.StateData is ProjectModule.Domain.ProjectStateData { SandboxConfiguration: { } configuration }
            && (AgentId == Guid.Empty || AgentId == configuration.CoordinatorAgentId.Value);
    }
}
