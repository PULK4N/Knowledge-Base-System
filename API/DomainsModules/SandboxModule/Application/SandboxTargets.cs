using ProjectModule.Persistence.Interfaces;
using ProjectModule.Shared;

namespace SandboxModule.Application;

/// <summary>
/// Searches the projects for the sandbox. Each project is read from the cached aggregate
/// state, so the search does not replay events.
/// </summary>
public sealed class SandboxTargets(
    IPolicyProjectSummaryRepository projectSummaries,
    SandboxProjects projects
) : ISandboxTargets
{
    public async Task<SandboxTarget?> Find(SandboxId sandboxId)
    {
        foreach (var summary in await projectSummaries.List())
        {
            var project = await projects.Get(summary.ProjectId);
            if (project is not null && project.Sandboxes.TryGetValue(sandboxId, out var sandbox))
                return new SandboxTarget(
                    new ProjectId(summary.ProjectId), project.ProjectName, sandbox.Id,
                    sandbox.AgentId.Value, sandbox.AgentCli, sandbox.RepositoryPath);
        }

        return null;
    }
}
