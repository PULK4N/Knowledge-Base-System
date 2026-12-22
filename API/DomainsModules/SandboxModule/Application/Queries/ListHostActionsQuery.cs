using ProjectModule.Application;
using ActionModule.Shared.Models;
using SandboxModule.Application.DTOs;

namespace SandboxModule.Application.Queries;

/// <summary>The host actions the executor may run, by name and short description.</summary>
public sealed class ListHostActionsQuery(SandboxProjects projects)
    : HostActionQuery<List<HostActionSummaryDto>>(projects)
{
    protected override async Task<List<HostActionSummaryDto>> ExecuteInternal(Executor executor) =>
        (await PermittedActions(executor))
            .Select(action => new HostActionSummaryDto(action.Name, FirstLine(action.Description)))
            .ToList();

    private static string FirstLine(string description) =>
        description
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .FirstOrDefault() ?? string.Empty;
}
