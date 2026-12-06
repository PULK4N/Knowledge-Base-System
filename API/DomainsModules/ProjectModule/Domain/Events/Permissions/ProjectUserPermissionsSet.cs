using System.Collections.Immutable;
using EventSourcing.Shared.Interfaces;
using EventSourcing.Shared.Models;
using ProjectModule.Shared;

namespace ProjectModule.Domain.Events;

public interface IProjectUserPermissionsSet : IEvent;

/// <summary>Replaces an agent's permissions on the project; an empty list removes the agent.</summary>
public readonly record struct ProjectUserPermissionsSetV1(
    AggregateId UserId,
    ImmutableArray<ProjectPermissionId> PermissionIds
) : IProjectUserPermissionsSet
{
    public object Apply(object stateData, EventExecutionInfo eventExecutionInfo)
    {
        var project = (ProjectStateData)stateData;

        if (PermissionIds.IsEmpty)
            project.UserPermissions.Remove(UserId);
        else
            project.UserPermissions[UserId] = [..PermissionIds];

        return project;
    }
}
