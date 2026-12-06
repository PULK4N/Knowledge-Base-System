using System.Collections.Immutable;
using EventSourcing.Shared.Interfaces;
using EventSourcing.Shared.Models;
using ProjectModule.Shared;

namespace IdentityModule.Domain.Events;

public interface IAccountProjectPermissionsSet : IEvent;

/// <summary>
/// The agent's permissions on one project, the same as the project holds for it;
/// an empty list removes the project.
/// </summary>
public sealed record AccountProjectPermissionsSetV1(
    AggregateId ProjectId,
    ImmutableArray<ProjectPermissionId> PermissionIds
) : IAccountProjectPermissionsSet
{
    public object Apply(object stateData, EventExecutionInfo eventExecutionInfo)
    {
        var account = (AccountStateData)stateData;

        if (PermissionIds.IsEmpty)
            account.ProjectPermissions.Remove(ProjectId);
        else
            account.ProjectPermissions[ProjectId] = [..PermissionIds];

        return account;
    }
}
