using ActionModule.Shared;
using ActionModule.Shared.Models;
using EventSourcing.Core;
using EventSourcing.Shared.Models;
using IdentityModule.Domain;
using IdentityModule.Domain.Events;
using IdentityModule.Shared;
using ProjectModule.Domain.Events;
using StateMachineIds = SharedModule.Constants.StateMachineIds;

namespace IdentityModule.Application.Commands;

/// <summary>
/// Deletes an agent and, in the same write, clears its permissions on every project its account
/// has permissions on. Its session keys stop working at once and its username becomes free again.
/// </summary>
public sealed class DeleteAgentCommand(StateMachineHandler handler) : Command<bool>
{
    public Guid AgentId { get; set; }

    public override Task<bool> IsAuthorized(Executor executor) => Task.FromResult(executor.IsAdministrator);

    public override Task<bool> CanExecute(Executor executor) => Task.FromResult(AgentId != Guid.Empty);

    protected override async Task<bool> ExecuteInternal(Executor executor)
    {
        var agentId = AggregateId.FromDatabaseGuid(AgentId);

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
}
