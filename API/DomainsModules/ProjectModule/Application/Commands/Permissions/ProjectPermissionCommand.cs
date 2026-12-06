using System.Collections.Immutable;
using ActionModule.Shared.Models;
using EventSourcing.Core;
using EventSourcing.Shared.Models;
using IdentityModule.Domain.Events;
using ProjectModule.Domain.Events;
using ProjectModule.Shared;
using StateMachineIds = SharedModule.Constants.StateMachineIds;

namespace ProjectModule.Application.Commands;

/// <summary>
/// Project permissions are managed only by the administrator, over REST. An agent with
/// projects.write could otherwise grant itself any project permission.
/// </summary>
public abstract class ProjectPermissionCommand(
    StateMachineHandler stateMachineHandler
) : ExistingProjectCommand(stateMachineHandler)
{
    public override Task<bool> IsAuthorized(Executor executor) =>
        Task.FromResult(executor.IsAdministrator);

    /// <summary>The agent's permissions on the project, written to the project and to the agent's account.</summary>
    protected static List<EventPayload> UserPermissionsPayloads(
        Executor executor,
        AggregateId projectId,
        AggregateId userId,
        ImmutableArray<ProjectPermissionId> permissionIds
    ) =>
    [
        CreatePayload(
            executor,
            projectId,
            StateMachineIds.Project,
            new ProjectUserPermissionsSetV1(userId, permissionIds)
        ),
        CreatePayload(
            executor,
            userId,
            StateMachineIds.Identity,
            new AccountProjectPermissionsSetV1(projectId, permissionIds)
        )
    ];
}
