using ActionModule.Shared;
using ActionModule.Shared.Models;
using SandboxModule.Application.DTOs;
using SandboxModule.Application.Tasks;
using SandboxModule.Shared;

namespace SandboxModule.Application.Commands;

public sealed class CompleteTaskCommand(TaskCompletion completion) : Command<bool>
{
    public TaskTurnReport Report { get; set; } = null!;

    public override Task<bool> IsAuthorized(Executor executor) =>
        Task.FromResult(executor is { SandboxSession: not null, IsSandboxSupervisor: true });

    protected override Task<bool> ExecuteInternal(Executor executor) =>
        completion.Finish(executor, Report);
}
