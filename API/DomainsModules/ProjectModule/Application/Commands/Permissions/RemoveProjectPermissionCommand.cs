using ActionModule.Shared.Models;
using EventSourcing.Core;
using EventSourcing.Shared.Models;
using ProjectModule.Domain;
using ProjectModule.Domain.Events;
using ProjectModule.Shared;
using StateMachineIds = SharedModule.Constants.StateMachineIds;

namespace ProjectModule.Application.Commands;

/// <summary>
/// Deletes the permission and, in the same write, takes it away from every agent that had it,
/// on the project and on the agent's account. The agents are read from the project state the
/// removal ran against, so a grant written just before is not missed.
/// </summary>
public sealed class RemoveProjectPermissionCommand(
    StateMachineHandler stateMachineHandler
) : ProjectPermissionCommand(stateMachineHandler)
{
    private readonly StateMachineHandler _stateMachineHandler = stateMachineHandler;

    public Guid PermissionId { get; set; }

    public override Task<bool> CanExecute(Executor executor) =>
        Task.FromResult(ProjectId != Guid.Empty && PermissionId != Guid.Empty);

    protected override async Task<object> ExecuteInternal(Executor executor)
    {
        var projectId = AggregateId.FromDatabaseGuid(ProjectId);
        var permissionId = ProjectPermissionId.FromDatabaseGuid(PermissionId);

        await _stateMachineHandler.ExecuteEvents(
            CreatePayload(
                executor,
                projectId,
                StateMachineIds.Project,
                new ProjectPermissionRemovedV1(permissionId)
            ),
            states =>
            {
                var project = (ProjectStateData)states
                    .Single(state => state.AggregateId == projectId)
                    .StateData;

                return project.UserPermissions
                    .Where(user => user.Value.Contains(permissionId))
                    .SelectMany(user => UserPermissionsPayloads(
                        executor,
                        projectId,
                        user.Key,
                        [..user.Value.Where(granted => granted != permissionId)]
                    ))
                    .ToList();
            }
        );

        return PolicyCommandResult.Ok;
    }
}
