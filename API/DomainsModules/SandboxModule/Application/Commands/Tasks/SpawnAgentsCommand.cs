using ActionModule.Shared;
using ActionModule.Shared.Models;
using SandboxModule.Application.DTOs;
using SandboxModule.Application.Tasks;
using SandboxModule.Shared;

namespace SandboxModule.Application.Commands;

public sealed class SpawnAgentsCommand(TaskDelegation delegation) : Command<DelegationResult>
{
    public Guid SessionId { get; set; }
    public Guid TurnId { get; set; }
    public List<SpawnTaskDto> Tasks { get; set; } = [];

    public override Task<bool> IsAuthorized(Executor executor) =>
        Task.FromResult(executor is { SandboxSession: not null, IsSandboxSupervisor: false });

    public override Task<bool> CanExecute(Executor executor) =>
        Task.FromResult(SessionId != Guid.Empty && TurnId != Guid.Empty && Tasks is { Count: > 0 });

    protected override Task<DelegationResult> ExecuteInternal(Executor executor) =>
        delegation.Spawn(executor, SessionId, TurnId, Tasks);
}
