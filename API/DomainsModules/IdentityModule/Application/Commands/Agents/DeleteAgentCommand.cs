using ActionModule.Shared;
using ActionModule.Shared.Models;
using EventSourcing.Core;
using EventSourcing.Shared.Models;
using IdentityModule.Domain;
using IdentityModule.Domain.Events;
using IdentityModule.Shared;
using ProjectModule.Domain;
using ProjectModule.Domain.Events;
using ProjectModule.Persistence.Interfaces;
using StateMachineIds = SharedModule.Constants.StateMachineIds;

namespace IdentityModule.Application.Commands;

/// <summary>
/// Deletes an agent and, in the same write, clears its permissions on every project its account
/// has permissions on. Its session keys stop working at once and its username becomes free again.
/// An agent that coordinates a project's sandboxes cannot be deleted until the project has another coordinator.
/// </summary>
public sealed class DeleteAgentCommand(StateMachineHandler handler, IPolicyProjectSummaryRepository projects)
    : Command<bool>
{
    public Guid AgentId { get; set; }

    public override Task<bool> IsAuthorized(Executor executor) => Task.FromResult(executor.IsAdministrator);

    public override Task<bool> CanExecute(Executor executor) => Task.FromResult(AgentId != Guid.Empty);

    protected override async Task<bool> ExecuteInternal(Executor executor)
    {
        var agentId = AggregateId.FromDatabaseGuid(AgentId);
        if (await CoordinatedProject() is { } coordinated)
            throw new InvalidOperationException(
                $"The agent coordinates project {coordinated.ProjectName}; choose another coordinator first.");

        await handler.ExecuteEvents(
            EventPayload.Create(executor.Id, agentId, StateMachineIds.Identity, new AgentDeletedV1()),
            states =>
            {
                var account = (AccountStateData)states.Single(state => state.AggregateId == agentId).StateData;
                return account.ProjectPermissions.Keys
                    .Select(projectId => EventPayload.Create(executor.Id, projectId,
                        StateMachineIds.Project, new ProjectUserPermissionsSetV1(agentId, [])))
                    // Invalidate stale editors even if this agent had no edges when deletion started.
                    .Append(EventPayload.Create(executor.Id, AgentCoordination.Id,
                        StateMachineIds.AgentCoordination, new AgentRemovedFromCoordinationV1(new UserId(AgentId))))
                    .ToList();
            });

        return true;
    }

    private async Task<ProjectStateData?> CoordinatedProject()
    {
        foreach (var summary in await projects.List())
            if ((await handler.GetByAggregateId(AggregateId.FromDatabaseGuid(summary.ProjectId)))?.StateData
                    is ProjectStateData { IsDeleted: false } project &&
                project.SandboxConfiguration?.CoordinatorAgentId.Value == AgentId)
                return project;
        return null;
    }
}
