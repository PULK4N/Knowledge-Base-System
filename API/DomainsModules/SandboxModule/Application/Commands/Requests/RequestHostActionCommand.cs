using ActionModule.Shared;
using ActionModule.Shared.Models;
using EventSourcing.Core;
using EventSourcing.Shared.Models;
using IdentityModule.Shared;
using ProjectModule.Application.HostActions;
using ProjectModule.Application.ProjectPermissions;
using ProjectModule.Shared;
using SandboxModule.Application.DTOs;
using SandboxModule.Domain.Events;
using SharedModule.Constants;

namespace SandboxModule.Application.Commands;

/// <summary>
/// An agent asks the host to run one of its project's actions. The project comes from the
/// repository path the hook sends, or from the sandbox a managed key names; the agent needs the action's project permission; the action's
/// schema and Lua turn the arguments into the script the runner will run.
/// </summary>
public sealed class RequestHostActionCommand(
    StateMachineHandler stateMachineHandler,
    SandboxProjects projects,
    HostActionWaiters waiters
) : Command<HostActionRequestResult>
{
    public const string DefaultToolResponse =
        "Host action {actionName} started as {actionId}; it runs in the background. Its result arrives as a "
        + "new message in this thread, and its output is written to {outputDir}.";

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

        var request = new HostActionRequestedV1(
                new ProjectId(project.Id.Value), action.Id, action.Name, Args, build.Shell!, build.Script!,
                RepositoryPath, new UserId(executor.Id.Value), SessionId, action.Weight, action.Timeout,
                action.AutoCompact, action.ResultMessage);
        await stateMachineHandler.ExecuteEvents(EventPayload.Create(
            executor.Id, AggregateId.FromDatabaseGuid(requestId), StateMachineIds.SandboxRequest,
            executor.SandboxSession is { } session
                ? new HostActionRequestedV2(request, session.SandboxId)
                : request));
        // Only after the event is saved, so a wait never finds an entry for a request that does not exist.
        waiters.TryAdd(requestId);

        var response = HostActionTemplate.Render(
            string.IsNullOrWhiteSpace(action.ToolResponse) ? DefaultToolResponse : action.ToolResponse,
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
