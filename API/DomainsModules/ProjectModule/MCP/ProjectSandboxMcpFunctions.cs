using System.ComponentModel;
using Microsoft.Extensions.AI;
using ProjectModule.Application.Commands;
using ProjectModule.Application.DTOs;
using ProjectModule.Application.Models;
using ProjectModule.Application.Queries;
using ProjectModule.Shared;

namespace ProjectModule.MCP;

/// <summary>A project's host actions, sandboxes and auto-create switch, for agents granted <c>sandbox.write</c>.</summary>
internal static class ProjectSandboxMcpFunctions
{
    private const string LuaContract =
        " The Lua script must define build(args, ctx) and return { shell = \"bash\" or \"pwsh\", script = \"...\" }; "
        + "the runner runs that script in the repository folder on the host. args is the request's arguments, "
        + "already checked against argsSchema. ctx has os (\"linux\", \"windows\" or \"macos\"), repoPath, projectId, "
        + "agentId, sessionId, actionId and actionName. quote_bash(text) and quote_pwsh(text) quote a value for the "
        + "shell. Lua has no file, OS or load functions and must return within one second. The script can write "
        + "files to $SANDBOX_OUTPUT_DIR.";

    private const string Templates =
        " toolResponse is the reply to host_action_request and resultMessage the message sent when the run ends; "
        + "empty uses the default. Placeholders: {actionName}, {actionId}, {outputDir}; resultMessage also has "
        + "{status}, {exitCode} and {files}.";

    public static List<AIFunction> Create() =>
        [
            ProjectMcpFunctions.Create(
                GetConfiguration,
                "project_sandbox_get",
                "Gets a project's sandbox setup: auto-create switch, repository paths, host actions with their Lua "
                + "scripts and argument schemas, sandboxes, and the project permissions an action can require."
            ),
            ProjectMcpFunctions.Create(
                SetAutoCreate,
                "project_sandbox_auto_create_set",
                "Turns on or off whether the sandbox runner keeps a container running for each of the project's sandboxes."
            ),
            ProjectMcpFunctions.Create(
                AddHostAction,
                "project_host_action_add",
                "Adds a host action to a project: a command sandbox agents may ask the runner to run on the host."
                + LuaContract + Templates
            ),
            ProjectMcpFunctions.Create(
                UpdateHostAction,
                "project_host_action_update",
                "Replaces every field of a project's host action." + LuaContract + Templates
            ),
            ProjectMcpFunctions.Create(
                RemoveHostAction,
                "project_host_action_remove",
                "Removes a host action from a project."
            ),
            ProjectMcpFunctions.Create(
                AddSandbox,
                "project_sandbox_add",
                "Adds a sandbox to a project: an agent account that runs in a container on one of the project's "
                + "repositories."
            ),
            ProjectMcpFunctions.Create(
                UpdateSandbox,
                "project_sandbox_update",
                "Replaces a sandbox's agent account, agent CLI and repository path."
            ),
            ProjectMcpFunctions.Create(
                RemoveSandbox,
                "project_sandbox_remove",
                "Removes a sandbox from a project; the runner removes its container."
            )
        ];

    private static Task<ProjectSandboxConfigurationDto?> GetConfiguration(
        IServiceProvider services,
        Guid projectId
    ) =>
        ProjectMcpActionExecutor.ExecuteQuery<
            GetProjectSandboxConfigurationQuery,
            ProjectSandboxConfigurationDto?
        >(services, query => query.ProjectId = projectId);

    private static Task<PolicyCommandResult> SetAutoCreate(
        IServiceProvider services,
        Guid projectId,
        bool enabled,
        Guid? sessionId = null,
        Guid? memoryAggregateId = null
    ) =>
        ProjectMcpActionExecutor.ExecuteCommand<SetSandboxAutoCreateCommand, PolicyCommandResult>(
            services,
            command =>
            {
                command.ProjectId = projectId;
                command.Enabled = enabled;
                SetSession(command, sessionId, memoryAggregateId);
            }
        );

    private static Task<HostActionAddedCommandResult> AddHostAction(
        IServiceProvider services,
        Guid projectId,
        [Description("The action's name, which agents pass to host_action_request.")]
        string name,
        [Description("What the action does; the first line is its short description in host_action_list.")]
        string description,
        [Description("Lua source defining build(args, ctx).")]
        string luaScript,
        [Description("ID of the project permission an agent needs to run the action.")]
        Guid permissionId,
        [Description("Stop the agent's turn as soon as it requests this action, unless the agent holds message.prevent-interrupt.")]
        bool interrupt,
        [Description("JSON Schema of the arguments, as JSON text. Empty means an object with any fields.")]
        string? argsSchema = null,
        [Description("None, or Heavy: only one Heavy action runs on the host at a time.")]
        string weight = "None",
        [Description("Minutes of the timeout; with timeoutSeconds 0 and 0 means 30 minutes.")]
        int timeoutMinutes = 0,
        [Description("Seconds of the timeout, added to timeoutMinutes.")]
        int timeoutSeconds = 0,
        [Description("Compact the agent's thread while the action runs.")]
        bool autoCompact = false,
        string? toolResponse = null,
        string? resultMessage = null,
        Guid? sessionId = null,
        Guid? memoryAggregateId = null
    ) =>
        ProjectMcpActionExecutor.ExecuteCommand<AddHostActionCommand, HostActionAddedCommandResult>(
            services,
            command => MapHostAction(
                command, projectId, name, description, luaScript, permissionId, argsSchema, weight,
                timeoutMinutes, timeoutSeconds, autoCompact, interrupt, toolResponse, resultMessage, sessionId,
                memoryAggregateId
            )
        );

    private static Task<PolicyCommandResult> UpdateHostAction(
        IServiceProvider services,
        Guid projectId,
        Guid actionId,
        [Description("The action's name, which agents pass to host_action_request.")]
        string name,
        [Description("What the action does; the first line is its short description in host_action_list.")]
        string description,
        [Description("Lua source defining build(args, ctx).")]
        string luaScript,
        [Description("ID of the project permission an agent needs to run the action.")]
        Guid permissionId,
        [Description("Stop the agent's turn as soon as it requests this action, unless the agent holds message.prevent-interrupt.")]
        bool interrupt,
        [Description("JSON Schema of the arguments, as JSON text. Empty means an object with any fields.")]
        string? argsSchema = null,
        [Description("None, or Heavy: only one Heavy action runs on the host at a time.")]
        string weight = "None",
        [Description("Minutes of the timeout; with timeoutSeconds 0 and 0 means 30 minutes.")]
        int timeoutMinutes = 0,
        [Description("Seconds of the timeout, added to timeoutMinutes.")]
        int timeoutSeconds = 0,
        [Description("Compact the agent's thread while the action runs.")]
        bool autoCompact = false,
        string? toolResponse = null,
        string? resultMessage = null,
        Guid? sessionId = null,
        Guid? memoryAggregateId = null
    ) =>
        ProjectMcpActionExecutor.ExecuteCommand<UpdateHostActionCommand, PolicyCommandResult>(
            services,
            command =>
            {
                command.ActionId = actionId;
                MapHostAction(
                    command, projectId, name, description, luaScript, permissionId, argsSchema, weight,
                    timeoutMinutes, timeoutSeconds, autoCompact, interrupt, toolResponse, resultMessage, sessionId,
                    memoryAggregateId
                );
            }
        );

    private static Task<PolicyCommandResult> RemoveHostAction(
        IServiceProvider services,
        Guid projectId,
        Guid actionId,
        Guid? sessionId = null,
        Guid? memoryAggregateId = null
    ) =>
        ProjectMcpActionExecutor.ExecuteCommand<RemoveHostActionCommand, PolicyCommandResult>(
            services,
            command =>
            {
                command.ProjectId = projectId;
                command.ActionId = actionId;
                SetSession(command, sessionId, memoryAggregateId);
            }
        );

    private static Task<SandboxAddedCommandResult> AddSandbox(
        IServiceProvider services,
        Guid projectId,
        [Description("ID of the agent account the sandbox runs as.")]
        Guid agentId,
        [Description("The repository path as the knowledge base knows it, one of the project's repository paths.")]
        string repositoryPath,
        [Description("The agent CLI in the container: Codex.")]
        string agentCli = "Codex",
        Guid? sessionId = null,
        Guid? memoryAggregateId = null
    ) =>
        ProjectMcpActionExecutor.ExecuteCommand<AddSandboxCommand, SandboxAddedCommandResult>(
            services,
            command => MapSandbox(command, projectId, agentId, repositoryPath, agentCli, sessionId, memoryAggregateId)
        );

    private static Task<PolicyCommandResult> UpdateSandbox(
        IServiceProvider services,
        Guid projectId,
        Guid sandboxId,
        [Description("ID of the agent account the sandbox runs as.")]
        Guid agentId,
        [Description("The repository path as the knowledge base knows it, one of the project's repository paths.")]
        string repositoryPath,
        [Description("The agent CLI in the container: Codex.")]
        string agentCli = "Codex",
        Guid? sessionId = null,
        Guid? memoryAggregateId = null
    ) =>
        ProjectMcpActionExecutor.ExecuteCommand<UpdateSandboxCommand, PolicyCommandResult>(
            services,
            command =>
            {
                command.SandboxId = sandboxId;
                MapSandbox(command, projectId, agentId, repositoryPath, agentCli, sessionId, memoryAggregateId);
            }
        );

    private static Task<PolicyCommandResult> RemoveSandbox(
        IServiceProvider services,
        Guid projectId,
        Guid sandboxId,
        Guid? sessionId = null,
        Guid? memoryAggregateId = null
    ) =>
        ProjectMcpActionExecutor.ExecuteCommand<RemoveSandboxCommand, PolicyCommandResult>(
            services,
            command =>
            {
                command.ProjectId = projectId;
                command.SandboxId = sandboxId;
                SetSession(command, sessionId, memoryAggregateId);
            }
        );

    private static void MapHostAction(
        HostActionDefinitionCommand command,
        Guid projectId,
        string name,
        string description,
        string luaScript,
        Guid permissionId,
        string? argsSchema,
        string weight,
        int timeoutMinutes,
        int timeoutSeconds,
        bool autoCompact,
        bool interrupt,
        string? toolResponse,
        string? resultMessage,
        Guid? sessionId,
        Guid? memoryAggregateId
    )
    {
        command.ProjectId = projectId;
        command.Name = name;
        command.Description = description;
        command.LuaScript = luaScript;
        command.PermissionId = permissionId;
        command.ArgsSchema = string.IsNullOrWhiteSpace(argsSchema) ? "{\"type\":\"object\"}" : argsSchema;
        command.Weight = ParseEnum<ActionWeight>(weight, nameof(weight));
        command.TimeoutMinutes = timeoutMinutes;
        command.TimeoutSeconds = timeoutSeconds;
        command.AutoCompact = autoCompact;
        command.Interrupt = interrupt;
        command.ToolResponse = toolResponse ?? string.Empty;
        command.ResultMessage = resultMessage ?? string.Empty;
        SetSession(command, sessionId, memoryAggregateId);
    }

    private static void MapSandbox(
        SandboxDefinitionCommand command,
        Guid projectId,
        Guid agentId,
        string repositoryPath,
        string agentCli,
        Guid? sessionId,
        Guid? memoryAggregateId
    )
    {
        command.ProjectId = projectId;
        command.AgentId = agentId;
        command.RepositoryPath = repositoryPath;
        command.AgentCli = ParseEnum<AgentCli>(agentCli, nameof(agentCli));
        SetSession(command, sessionId, memoryAggregateId);
    }

    private static void SetSession(ProjectCommand command, Guid? sessionId, Guid? memoryAggregateId)
    {
        command.SessionId = sessionId.GetValueOrDefault();
        command.MemoryAggregateId = memoryAggregateId.GetValueOrDefault();
    }

    private static T ParseEnum<T>(string value, string parameter) where T : struct, Enum =>
        Enum.TryParse<T>(value, ignoreCase: true, out var parsed) && Enum.IsDefined(parsed)
            ? parsed
            : throw new ArgumentException(
                $"{parameter} must be one of: {string.Join(", ", Enum.GetNames<T>())}.", parameter);
}
