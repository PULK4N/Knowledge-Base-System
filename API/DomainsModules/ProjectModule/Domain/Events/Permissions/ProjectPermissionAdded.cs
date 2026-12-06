using EventSourcing.Shared.Interfaces;
using EventSourcing.Shared.Models;
using ProjectModule.Shared;

namespace ProjectModule.Domain.Events;

public interface IProjectPermissionAdded : IEvent;

public readonly record struct ProjectPermissionAddedV1(
    ProjectPermissionId PermissionId,
    string Key
) : IProjectPermissionAdded
{
    public object Apply(object stateData, EventExecutionInfo eventExecutionInfo)
    {
        var project = (ProjectStateData)stateData;
        project.Permissions[PermissionId] = Key;
        return project;
    }
}
