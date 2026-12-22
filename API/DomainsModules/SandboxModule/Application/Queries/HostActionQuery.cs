using ProjectModule.Application;
using ActionModule.Shared;
using ActionModule.Shared.Models;
using ProjectModule.Application.ProjectPermissions;
using ProjectModule.Domain.Models;

namespace SandboxModule.Application.Queries;

/// <summary>
/// Reads the host actions of the project linked to <see cref="RepositoryPath"/> that the executor may
/// run. The plugin hook sends the repository path, as it does for <c>host_action_request</c>; a managed
/// sandbox key replaces it with its sandbox's folder.
/// </summary>
public abstract class HostActionQuery<TResult>(SandboxProjects projects) : Query<TResult>
{
    public string RepositoryPath { get; set; } = string.Empty;

    public override Task<bool> CanExecute(Executor executor) =>
        Task.FromResult(!string.IsNullOrWhiteSpace(RepositoryPath));

    protected async Task<List<HostAction>> PermittedActions(Executor executor)
    {
        RepositoryPath = await projects.RepositoryPathOf(executor, RepositoryPath);
        var project = await projects.GetByRepositoryPath(RepositoryPath)
            ?? throw new InvalidOperationException($"No project is linked to repository path '{RepositoryPath}'.");

        return project.HostActions.Values
            .Where(action => ProjectPermissionCheck.Has(executor, project, action.PermissionId))
            .OrderBy(action => action.Name, StringComparer.Ordinal)
            .ToList();
    }
}
