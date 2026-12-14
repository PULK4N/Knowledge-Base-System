using System.ComponentModel;
using System.Text.Json;
using ActionModule.Shared;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using SandboxModule.Application.Commands;
using SandboxModule.Application.DTOs;
using SandboxModule.Application.Queries;

namespace SandboxModule.MCP;

public static class SandboxMcpFunctions
{
    public const string HostActionRequestTool = "host_action_request";
    public const string HostActionListTool = "host_action_list";
    public const string HostActionGetTool = "host_action_get";

    public static List<AIFunction> Create() =>
    [
        AIFunctionFactory.Create(
            ListHostActions,
            new AIFunctionFactoryOptions
            {
                Name = HostActionListTool,
                Description =
                    "Lists the host actions you may run on the host machine, by name and short description. "
                    + "Get an action's argument schema with host_action_get before running it with "
                    + "host_action_request.",
                ConfigureParameterBinding = HideRepositoryPath
            }),
        AIFunctionFactory.Create(
            GetHostAction,
            new AIFunctionFactoryOptions
            {
                Name = HostActionGetTool,
                Description =
                    "Gets one host action you may run: its full description, the JSON Schema of its arguments, "
                    + "its weight (Heavy runs one at a time on the host), timeout, whether your thread is "
                    + "compacted while it runs, and whether your turn stops after you request it. Returns null "
                    + "when there is no such action or you may not run it.",
                ConfigureParameterBinding = HideRepositoryPath
            }),
        AIFunctionFactory.Create(
            RequestHostAction,
            new AIFunctionFactoryOptions
            {
                Name = HostActionRequestTool,
                Description =
                    "Runs one of the project's host actions on the host machine, in the background. "
                    + "host_action_list lists the actions you may run and host_action_get gives the JSON Schema "
                    + "of their arguments. The reply comes at once; the result arrives later as a message in "
                    + "this thread.",
                // The plugin hook fills these in; the agent never chooses them.
                ConfigureParameterBinding = parameter =>
                    parameter.Name is "repositoryPath" or "sessionId"
                        ? new AIFunctionFactoryOptions.ParameterBindingOptions { ExcludeFromSchema = true }
                        : default
            })
    ];

    // The plugin hook fills in the repository path; the agent never chooses it.
    private static AIFunctionFactoryOptions.ParameterBindingOptions HideRepositoryPath(
        System.Reflection.ParameterInfo parameter
    ) =>
        parameter.Name is "repositoryPath"
            ? new AIFunctionFactoryOptions.ParameterBindingOptions { ExcludeFromSchema = true }
            : default;

    private static async Task<List<HostActionSummaryDto>> ListHostActions(
        IServiceProvider services,
        string? repositoryPath = null
    )
    {
        var query = services.GetRequiredService<ListHostActionsQuery>();
        query.RepositoryPath = RequiredRepositoryPath(repositoryPath);

        var executor = await services.GetRequiredService<IExecutorProvider>().GetExecutor();
        return await query.Execute(executor);
    }

    private static async Task<HostActionDto?> GetHostAction(
        IServiceProvider services,
        [Description("The host action's name, as host_action_list gives it.")]
        string action,
        string? repositoryPath = null
    )
    {
        var query = services.GetRequiredService<GetHostActionQuery>();
        query.Action = action;
        query.RepositoryPath = RequiredRepositoryPath(repositoryPath);

        var executor = await services.GetRequiredService<IExecutorProvider>().GetExecutor();
        return await query.Execute(executor);
    }

    private static string RequiredRepositoryPath(string? repositoryPath) =>
        repositoryPath
        ?? throw new InvalidOperationException(
            "No repository path was sent; the knowledge base plugin hook must add it.");

    private static async Task<HostActionRequestResult> RequestHostAction(
        IServiceProvider services,
        [Description("The host action's name.")]
        string action,
        [Description("A JSON object that matches the action's argument schema.")]
        JsonElement? args = null,
        string? repositoryPath = null,
        Guid? sessionId = null
    )
    {
        var command = services.GetRequiredService<RequestHostActionCommand>();
        command.Action = action;
        command.Args = args is { ValueKind: not JsonValueKind.Undefined and not JsonValueKind.Null } value
            ? value.GetRawText()
            : "{}";
        command.RepositoryPath = RequiredRepositoryPath(repositoryPath);
        command.SessionId = sessionId.GetValueOrDefault();

        var executor = await services.GetRequiredService<IExecutorProvider>().GetExecutor();
        return await command.Execute(executor);
    }
}
