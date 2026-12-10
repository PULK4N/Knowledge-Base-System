using ActionModule.Shared;
using ActionModule.Shared.Models;
using EventSourcing.Core;
using EventSourcing.Shared.Models;
using SandboxModule.Application.DTOs;
using SandboxModule.Application.Hooks;
using SandboxModule.Domain;
using SandboxModule.Shared;
using SettingsModule.Shared;

namespace SandboxModule.Application.Queries;

/// <summary>
/// Blocks until the host action request completes or the default wait time from settings runs out.
/// Null when the request does not exist.
/// </summary>
public sealed class WaitForHostActionQuery(
    HostActionWaiters waiters,
    StateMachineHandler stateMachineHandler,
    IHostActionWaitSettings settings
) : Query<HostActionWaitResult?>
{
    public Guid RequestId { get; set; }

    /// <summary>Ends the wait early when the caller goes away.</summary>
    public CancellationToken Aborted { get; set; }

    public override Task<bool> CanExecute(Executor executor) =>
        Task.FromResult(RequestId != Guid.Empty);

    protected override async Task<HostActionWaitResult?> ExecuteInternal(Executor executor)
    {
        if (!waiters.TryGet(RequestId, out var result))
        {
            // No entry, for example after an API restart: the state decides, and a new entry is added.
            var request = await Read();
            if (request is null || request.Status == HostActionRequestStatus.Completed)
                return ToResult(request);

            waiters.TryAdd(RequestId);
            // The request may have completed between the read and TryAdd, when no entry could be completed.
            request = await Read();
            if (request!.Status == HostActionRequestStatus.Completed || !waiters.TryGet(RequestId, out result))
                return ToResult(await Read());
        }

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(Aborted);
        timeout.CancelAfter(await settings.GetDefaultWaitTime());
        try
        {
            return new HostActionWaitResult(true, HostActionRequestStatus.Completed, await result.WaitAsync(timeout.Token));
        }
        catch (OperationCanceledException) when (!Aborted.IsCancellationRequested)
        {
            return ToResult(await Read());
        }
    }

    private async Task<HostActionRequestStateData?> Read() =>
        (await stateMachineHandler.GetByAggregateId(AggregateId.FromDatabaseGuid(RequestId)))?.StateData
            is HostActionRequestStateData { IsCreated: true } request
            ? request
            : null;

    private static HostActionWaitResult? ToResult(HostActionRequestStateData? request) =>
        request is null ? null
        : request.Status == HostActionRequestStatus.Completed
            ? new HostActionWaitResult(true, request.Status, SandboxAgentQueueHook.RenderResult(request))
            : new HostActionWaitResult(false, request.Status, null);
}
