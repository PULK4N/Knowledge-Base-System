using ProjectModule.Application;
using System.Text.Json;
using ActionModule.Shared.Models;
using SandboxModule.Application.DTOs;

namespace SandboxModule.Application.Queries;

/// <summary>One host action the executor may run, with its argument schema; null when there is none.</summary>
public sealed class GetHostActionQuery(SandboxProjects projects) : HostActionQuery<HostActionDto?>(projects)
{
    public string Action { get; set; } = string.Empty;

    public override async Task<bool> CanExecute(Executor executor) =>
        await base.CanExecute(executor) && !string.IsNullOrWhiteSpace(Action);

    protected override async Task<HostActionDto?> ExecuteInternal(Executor executor)
    {
        var action = (await PermittedActions(executor)).FirstOrDefault(value => value.Name == Action.Trim());
        if (action is null)
            return null;

        using var schema = JsonDocument.Parse(action.ArgsSchema);
        return new HostActionDto(action.Name, action.Description.Trim(), schema.RootElement.Clone());
    }
}
