using System.Collections.Immutable;
using ActionModule.Shared.Models;
using EventSourcing.Core;
using EventSourcing.Shared.Models;
using ProjectModule.Domain.Events;
using ProjectModule.Shared;

namespace ProjectModule.Application.Commands;

/// <summary>
/// Replaces an agent's permissions on the project and writes the same permissions to the agent's
/// account in one write, so deleting the agent or the project can clean up the other side.
/// The account validators refuse the administrator, unknown accounts and deleted agents.
/// </summary>
public sealed class SetProjectUserPermissionsCommand(
    StateMachineHandler stateMachineHandler
) : ProjectPermissionCommand(stateMachineHandler)
{
    public Guid UserId { get; set; }
    public List<Guid> PermissionIds { get; set; } = [];

    public override Task<bool> CanExecute(Executor executor) =>
        Task.FromResult(ProjectId != Guid.Empty && UserId != Guid.Empty);

    protected override async Task<object> ExecuteInternal(Executor executor)
    {
        var projectId = AggregateId.FromDatabaseGuid(ProjectId);
        var userId = AggregateId.FromDatabaseGuid(UserId);
        ImmutableArray<ProjectPermissionId> permissionIds =
            [..PermissionIds.Distinct().Select(ProjectPermissionId.FromDatabaseGuid)];

        await ExecuteEvents(
            UserPermissionsPayloads(executor, projectId, userId, permissionIds)
        );

        return PolicyCommandResult.Ok;
    }
}
