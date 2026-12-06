using ActionModule.Shared.Models;
using EventSourcing.Shared.Models;
using ProjectModule.Domain;
using ProjectModule.Shared;

namespace ProjectModule.Application.ProjectPermissions;

/// <summary>The check a project background action runs before acting for an executor.</summary>
public static class ProjectPermissionCheck
{
    /// <remarks>Administrators are never stored in the project's grants, so they pass here.</remarks>
    public static bool Has(Executor executor, ProjectStateData project, ProjectPermissionId permissionId) =>
        executor.IsAdministrator
        || project.HasPermission(AggregateId.FromDatabaseGuid(executor.Id.Value), permissionId);
}
