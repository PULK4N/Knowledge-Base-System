using ActionModule.Shared;
using ActionModule.Shared.Models;

namespace SandboxModule.Application.Commands;

/// <summary>The runner logs in as an administrator agent; nobody else claims or completes runs.</summary>
public abstract class RunnerCommand<TResult> : Command<TResult>
{
    public Guid RequestId { get; set; }

    public override Task<bool> IsAuthorized(Executor executor) =>
        Task.FromResult(executor.IsAdministrator);

    public override Task<bool> CanExecute(Executor executor) =>
        Task.FromResult(RequestId != Guid.Empty);
}
