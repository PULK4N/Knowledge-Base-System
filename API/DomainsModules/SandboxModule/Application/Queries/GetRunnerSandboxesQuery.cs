using ProjectModule.Application;
using ActionModule.Shared;
using ProjectModule.Shared;
using ActionModule.Shared.Models;
using ProjectModule.Persistence.Interfaces;
using SandboxModule.Application.DTOs;

namespace SandboxModule.Application.Queries;

/// <summary>Every sandbox of every project with auto-create on: the containers the runner keeps.</summary>
public sealed class GetRunnerSandboxesQuery(
    IPolicyProjectSummaryRepository projectSummaries,
    SandboxProjects projects
) : Query<List<RunnerSandboxDto>>
{
    public override Task<bool> IsAuthorized(Executor executor) =>
        Task.FromResult(executor.IsAdministrator);

    protected override async Task<List<RunnerSandboxDto>> ExecuteInternal(Executor executor)
    {
        var sandboxes = new List<RunnerSandboxDto>();
        foreach (var summary in await projectSummaries.List())
        {
            var project = await projects.Get(summary.ProjectId);
            if (project?.SandboxConfiguration is not { AutoCreateSandboxes: true } config)
                continue;

            foreach (var sandbox in config.Sandboxes.Values.OrderBy(item => item.RepositoryPath, StringComparer.Ordinal))
            {
                var members = await projects.Members(new SandboxSession(new ProjectId(summary.ProjectId), sandbox.Id));
                sandboxes.Add(new RunnerSandboxDto(summary.ProjectId, project.ProjectName, sandbox.Id.Value,
                    config.CoordinatorAgentId.Value, sandbox.AgentCli, members.Select(id => id.Value).Order().ToList(),
                    await projects.AgentModels(members), sandbox.RepositoryPath));
            }
        }

        return sandboxes;
    }
}
