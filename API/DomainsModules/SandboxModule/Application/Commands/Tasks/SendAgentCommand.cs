using ActionModule.Shared;
using ActionModule.Shared.Models;
using SandboxModule.Application.DTOs;
using SandboxModule.Application.Tasks;
using SandboxModule.Shared;

namespace SandboxModule.Application.Commands;

public sealed class SendAgentCommand(TaskDelegation delegation) : Command<DelegationResult>
{
    public Guid SessionId { get; set; }
    public Guid TaskId { get; set; }
    public string Message { get; set; } = "";

    public override Task<bool> IsAuthorized(Executor executor) =>
        Task.FromResult(executor is { SandboxSession: not null, IsSandboxSupervisor: false });

    public override Task<bool> CanExecute(Executor executor) =>
        Task.FromResult(SessionId != Guid.Empty && TaskId != Guid.Empty && !string.IsNullOrWhiteSpace(Message));

    protected override Task<DelegationResult> ExecuteInternal(Executor executor) =>
        delegation.Send(executor, SessionId, new TaskId(TaskId), Message);
}
