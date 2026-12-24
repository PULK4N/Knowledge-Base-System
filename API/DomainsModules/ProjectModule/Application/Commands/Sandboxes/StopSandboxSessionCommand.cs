using ActionModule.Shared;
using ActionModule.Shared.Models;
using ProjectModule.Application.Sandboxes;
using ProjectModule.Shared;

namespace ProjectModule.Application.Commands;

/// <summary>Ends the running turn of a sandbox session. Its sub-agents keep working.</summary>
public sealed class StopSandboxSessionCommand(ISandboxServer server, SandboxProjects projects) : Command<bool>
{
    public Guid ProjectId { get; set; }
    public Guid SandboxId { get; set; }
    public Guid ThreadId { get; set; }

    public override Task<bool> IsAuthorized(Executor executor) =>
        Task.FromResult(executor.IsAdministrator);

    public override Task<bool> CanExecute(Executor executor) =>
        Task.FromResult(ProjectId != Guid.Empty && SandboxId != Guid.Empty && ThreadId != Guid.Empty);

    protected override async Task<bool> ExecuteInternal(Executor executor)
    {
        await projects.WithSandbox(ProjectId, SandboxId);
        var sandboxId = new SandboxId(SandboxId);
        var session = await projects.SessionIn(sandboxId, ThreadId);
        await server.Stop(sandboxId, session.AgentId!.Value, ThreadId, CancellationToken.None);
        return true;
    }
}
