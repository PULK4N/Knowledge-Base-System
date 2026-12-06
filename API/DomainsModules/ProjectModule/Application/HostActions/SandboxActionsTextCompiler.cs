using ActionModule.Shared.Models;
using ProjectModule.Application.ProjectPermissions;
using ProjectModule.Domain;

namespace ProjectModule.Application.HostActions;

/// <summary>
/// Builds the "# Host actions" section: the project's host actions the calling agent may run, with
/// their argument schemas, and how to call <c>host_action_request</c>. The administrator gets no
/// section: it is not a sandbox agent and runs commands on the host itself.
/// </summary>
public static class SandboxActionsTextCompiler
{
    public static string Compile(Executor executor, ProjectStateData project)
    {
        if (executor.IsAdministrator)
            return string.Empty;

        var actions = project.HostActions.Values
            .Where(action => ProjectPermissionCheck.Has(executor, project, action.PermissionId))
            .OrderBy(action => action.Name, StringComparer.Ordinal)
            .ToList();
        if (actions.Count == 0)
            return string.Empty;

        var entries = actions.Select(action =>
            $"## {action.Name}\n"
            + (string.IsNullOrWhiteSpace(action.Description) ? string.Empty : $"{action.Description.Trim()}\n")
            + $"Arguments (JSON Schema): `{action.ArgsSchema.Trim()}`");

        return "# Host actions\n"
            + "Run these on the host with the `host_action_request` tool: `action` is the name, `args` a JSON "
            + "object that matches the schema. Every action runs in the background: the tool replies at once, "
            + "and the result arrives later as a new message in this thread.\n\n"
            + string.Join("\n\n", entries);
    }
}
