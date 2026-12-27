using ProjectModule.Application;
using ActionModule.Shared;
using ActionModule.Shared.Models;
using System.Text.Json;
using EventSourcing.Shared.Models;
using IdentityModule.Shared;
using ProjectModule.Application.HostActions;
using ProjectModule.Application.ProjectPermissions;
using ProjectModule.Shared;
using SandboxModule.Application.DTOs;
using SandboxModule.Shared;
using SharedModule.DistributedMessaging.Publishing;

namespace SandboxModule.Application.Commands;

/// <summary>
/// An agent asks the host to run one of its project's actions. The project comes from the
/// repository path the hook sends, or from the sandbox a managed key names; the agent needs the action's project permission; the action's
/// schema and Lua turn the arguments into the script the runner will run.
/// </summary>
public sealed class RequestHostActionCommand(
    IQueuePublisher publisher,
    SandboxProjects projects,
    HostActionWaiters waiters,
    AgentQueueSender sender
) : Command<HostActionRequestResult>
{
    public const string DefaultToolResponse =
        "Host action {actionName} started as {actionId}; it runs in the background. Its result arrives as a "
        + "new message in this thread, and its output is written to {outputDir}.";

    public const string DefaultToolResponseWithoutResult =
        "Host action {actionName} started as {actionId}; it runs in the background. No message follows: its output "
        + "is written to {outputDir}, and output.log there ends with a line 'finished: <status>, exit code <code>'.";

    public string Action { get; set; } = string.Empty;

    /// <summary>The arguments as a JSON object.</summary>
    public string Args { get; set; } = "{}";

    public string RepositoryPath { get; set; } = string.Empty;
    public Guid SessionId { get; set; }

    public override Task<bool> CanExecute(Executor executor) =>
        Task.FromResult(
            !string.IsNullOrWhiteSpace(Action)
            && !string.IsNullOrWhiteSpace(RepositoryPath)
            && SessionId != Guid.Empty
        );

    protected override async Task<HostActionRequestResult> ExecuteInternal(Executor executor)
    {
        RepositoryPath = await projects.RepositoryPathOf(executor, RepositoryPath);
        var project = await projects.GetByRepositoryPath(RepositoryPath)
            ?? throw new InvalidOperationException($"No project is linked to repository path '{RepositoryPath}'.");
        var action = project.HostActions.Values.FirstOrDefault(value => value.Name == Action.Trim())
            ?? throw new InvalidOperationException($"The project has no host action named '{Action}'.");
        if (!ProjectPermissionCheck.Has(executor, project, action.PermissionId))
            throw new UnauthorizedAccessException($"You may not run the host action '{action.Name}'.");

        var requestId = DatabaseFriendlyGuidGenerator.NewGuid();
        var build = HostActionScriptEngine.Build(
            action.ArgsSchema,
            action.LuaScript,
            string.IsNullOrWhiteSpace(Args) ? "{}" : Args,
            new HostActionContext(
                HostActionContext.OsFromPath(RepositoryPath), RepositoryPath, project.Id.Value,
                executor.Id.Value, SessionId, requestId, action.Name)
        );
        if (!build.IsAccepted)
            return new HostActionRequestResult(false, null, build.RejectionReason!, false);

        var sandboxId = executor.SandboxSession?.SandboxId;
        var request = new HostActionRequestDto(
            requestId, project.Id.Value, action.Name, RepositoryPath, build.Shell!, build.Script!, action.Weight,
            action.Timeout.TotalSeconds, ".sandbox/" + HostActionOutput.FolderName(action.Name, requestId),
            executor.Id.Value, SessionId, sandboxId?.Value, action.ResultMessage,
            action.Interrupt, null);
        // Before the run is queued, so a run that finishes at once still finds its waiter.
        waiters.TryAdd(requestId);
        await publisher.Send(HostActionQueue.ForRepository(RepositoryPath),
            JsonSerializer.Serialize(request, AgentQueueJson.Options), CancellationToken.None);
        if (action.AutoCompact)
            await sender.Send(new ProjectId(project.Id.Value), sandboxId, new UserId(executor.Id.Value),
                new AgentQueueMessage(AgentQueueMessage.CompactKind, SessionId, null, requestId));

        var response = HostActionTemplate.Render(
            !string.IsNullOrWhiteSpace(action.ToolResponse) ? action.ToolResponse
                : action.Interrupt ? DefaultToolResponse : DefaultToolResponseWithoutResult,
            new Dictionary<string, string?>
            {
                ["actionName"] = action.Name,
                ["actionId"] = requestId.ToString("D"),
                ["outputDir"] = HostActionOutput.ContainerDir(action.Name, requestId)
            });
        // Administrators hold every permission, so they are never interrupted either.
        var interrupt = action.Interrupt && !executor.Has(Permissions.MessagePreventInterrupt);
        return new HostActionRequestResult(true, requestId, response, interrupt);
    }
}
