using ActionModule.Shared;
using ActionModule.Shared.Models;
using IdentityModule.Shared;
using ProjectModule.Application.HostActions;
using ProjectModule.Shared;
using SandboxModule.Application.DTOs;
using SandboxModule.Shared;

namespace SandboxModule.Application.Commands;

/// <summary>
/// The runner reports how a run ended, sending the run back as it received it. The result wakes whoever waits
/// for the request, and goes to the requesting thread when the run asks for it.
/// </summary>
public sealed class CompleteHostActionRequestCommand(HostActionWaiters waiters, AgentQueueSender sender)
    : Command<bool>
{
    public const string DefaultResultMessage =
        "Host action {actionName} ({actionId}) finished: {status}, exit code {exitCode}. "
        + "Output is in {outputDir}: {files}.";

    public HostActionRequestDto? Request { get; set; }
    public HostActionOutcome Outcome { get; set; }

    /// <summary>Missing when the command never started.</summary>
    public int? ExitCode { get; set; }

    /// <summary>File names found in the output folder.</summary>
    public List<string> Files { get; set; } = [];

    /// <summary>The runner logs in as an administrator agent; nobody else completes runs.</summary>
    public override Task<bool> IsAuthorized(Executor executor) => Task.FromResult(executor.IsAdministrator);

    public override Task<bool> CanExecute(Executor executor) => Task.FromResult(Request is { Id: var id } && id != Guid.Empty);

    protected override async Task<bool> ExecuteInternal(Executor executor)
    {
        var request = Request!;
        var result = HostActionTemplate.Render(
            string.IsNullOrWhiteSpace(request.ResultMessage) ? DefaultResultMessage : request.ResultMessage,
            new Dictionary<string, string?>
            {
                ["actionName"] = request.ActionName,
                ["actionId"] = request.Id.ToString("D"),
                ["outputDir"] = HostActionOutput.ContainerDir(request.ActionName, request.Id),
                ["status"] = Outcome.ToTemplateValue(),
                ["exitCode"] = ExitCode?.ToString(),
                ["files"] = Files.Count == 0 ? null : string.Join(", ", Files.Where(file => !string.IsNullOrWhiteSpace(file)))
            });
        waiters.Complete(request.Id, result);
        if (!request.SendResult)
            return true;
        await sender.Send(new ProjectId(request.ProjectId),
            request.SandboxId is { } sandbox ? new SandboxId(sandbox) : null, new UserId(request.AgentId),
            new AgentQueueMessage(AgentQueueMessage.ResultKind, request.SessionId, result, request.Id));
        return true;
    }
}
