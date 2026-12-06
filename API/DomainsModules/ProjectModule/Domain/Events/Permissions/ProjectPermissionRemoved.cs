using EventSourcing.Shared.Interfaces;
using EventSourcing.Shared.Models;
using ProjectModule.Shared;

namespace ProjectModule.Domain.Events;

public interface IProjectPermissionRemoved : IEvent;

/// <summary>
/// Removes the permission itself. The command writes, in the same write, a
/// <see cref="ProjectUserPermissionsSetV1"/> for every agent that had it, so the project
/// and the agents' accounts stay equal.
/// </summary>
public readonly record struct ProjectPermissionRemovedV1(
    ProjectPermissionId PermissionId
) : IProjectPermissionRemoved
{
    public object Apply(object stateData, EventExecutionInfo eventExecutionInfo)
    {
        var project = (ProjectStateData)stateData;
        project.Permissions.Remove(PermissionId);
        return project;
    }
}
