using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;

namespace SandboxModule.Application;

/// <summary>
/// One completion source per open host action request, so callers of the wait endpoint wake as soon
/// as the request completes. It lives only in memory: the request's events stay the source of truth,
/// and a wait that finds no entry (after a restart) reads the state instead.
/// </summary>
public sealed class HostActionWaiters
{
    private readonly ConcurrentDictionary<Guid, TaskCompletionSource<string>> _waiters = new();

    public void TryAdd(Guid requestId) =>
        _waiters.TryAdd(requestId, new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously));

    /// <summary>The task that completes with the rendered result message.</summary>
    public bool TryGet(Guid requestId, [NotNullWhen(true)] out Task<string>? result)
    {
        result = _waiters.TryGetValue(requestId, out var waiter) ? waiter.Task : null;
        return result is not null;
    }

    /// <summary>Wakes every waiter of the request and forgets it; does nothing when nobody added it.</summary>
    public void Complete(Guid requestId, string message)
    {
        if (_waiters.TryRemove(requestId, out var waiter))
            waiter.TrySetResult(message);
    }
}
