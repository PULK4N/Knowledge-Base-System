using System.ComponentModel;
using System.Text.Json;
using ActionModule.Shared;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using SandboxModule.Application.Commands;
using SandboxModule.Application.DTOs;

namespace SandboxModule.MCP;

public static class SandboxMcpFunctions
{
    public const string HostActionRequestTool = "host_action_request";

    public static List<AIFunction> Create() =>
    [
        AIFunctionFactory.Create(
            RequestHostAction,
            new AIFunctionFactoryOptions
            {
                Name = HostActionRequestTool,
                Description =
                    "Runs one of the project's host actions on the host machine, in the background. The actions "
                    + "you may run, and the JSON Schema of their arguments, are listed under '# Host actions' in "
                    + "your policies. The reply comes at once; the result arrives later as a message in this thread.",
                // The plugin hook fills these in; the agent never chooses them.
                ConfigureParameterBinding = parameter =>
                    parameter.Name is "repositoryPath" or "sessionId"
                        ? new AIFunctionFactoryOptions.ParameterBindingOptions { ExcludeFromSchema = true }
                        : default
            })
    ];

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
        command.RepositoryPath = repositoryPath
            ?? throw new InvalidOperationException(
                "No repository path was sent; the knowledge base plugin hook must add it.");
        command.SessionId = sessionId.GetValueOrDefault();

        var executor = await services.GetRequiredService<IExecutorProvider>().GetExecutor();
        return await command.Execute(executor);
    }
}
