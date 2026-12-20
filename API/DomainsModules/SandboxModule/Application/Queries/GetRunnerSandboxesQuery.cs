using ActionModule.Shared;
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
            if (project is not { AutoCreateSandboxes: true })
                continue;

            sandboxes.AddRange(project.Sandboxes.Values
                .OrderBy(sandbox => sandbox.RepositoryPath, StringComparer.Ordinal)
                .Select(sandbox => new RunnerSandboxDto(
                    summary.ProjectId, project.ProjectName, sandbox.Id.Value, (project.SandboxConfiguration?.CoordinatorAgentId ?? sandbox.AgentId).Value,
                    sandbox.AgentCli, sandbox.RepositoryPath)));
        }

        return sandboxes;
    }
}
