using ActionModule.Shared;
using ActionModule.Shared.Models;
using SandboxModule.Application.DTOs;
using SettingsModule.Shared;

namespace SandboxModule.Application.Queries;

/// <summary>
/// Blocks until the host action request completes or the default wait time from settings runs out.
/// Null when the request has no waiter: it does not exist, or it was requested before the API restarted.
/// </summary>
public sealed class WaitForHostActionQuery(HostActionWaiters waiters, IHostActionWaitSettings settings)
    : Query<HostActionWaitResult?>
{
    public Guid RequestId { get; set; }

    /// <summary>Ends the wait early when the caller goes away.</summary>
    public CancellationToken Aborted { get; set; }

    public override Task<bool> CanExecute(Executor executor) =>
        Task.FromResult(RequestId != Guid.Empty);

    protected override async Task<HostActionWaitResult?> ExecuteInternal(Executor executor)
    {
        if (!waiters.TryGet(RequestId, out var result))
            return null;

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(Aborted);
        timeout.CancelAfter(await settings.GetDefaultWaitTime());
        try
        {
            return new HostActionWaitResult(true, await result.WaitAsync(timeout.Token));
        }
        catch (OperationCanceledException) when (!Aborted.IsCancellationRequested)
        {
            return new HostActionWaitResult(false, null);
        }
    }
}
