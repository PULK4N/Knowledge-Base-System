using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;

namespace SandboxModule.Application;

/// <summary>
/// One completion source per host action request, so callers of the wait endpoint wake as soon as the request
/// completes, and a wait that starts later still reads the result. It lives only in memory, so requests made
/// before an API restart cannot be waited on; completed requests are forgotten after a day.
/// </summary>
public sealed class HostActionWaiters(TimeProvider clock)
{
    private static readonly TimeSpan KeepCompleted = TimeSpan.FromDays(1);

    private readonly ConcurrentDictionary<Guid, Waiter> _waiters = new();

    public void TryAdd(Guid requestId)
    {
        var now = clock.GetUtcNow();
        foreach (var (id, waiter) in _waiters)
            if (now - waiter.CompletedAt > KeepCompleted)
                _waiters.TryRemove(id, out _);
        _waiters.TryAdd(requestId, new Waiter());
    }

    /// <summary>The task that completes with the rendered result message.</summary>
    public bool TryGet(Guid requestId, [NotNullWhen(true)] out Task<string>? result)
    {
        result = _waiters.TryGetValue(requestId, out var waiter) ? waiter.Result.Task : null;
        return result is not null;
    }

    /// <summary>Wakes every waiter of the request; does nothing when nobody added it.</summary>
    public void Complete(Guid requestId, string message)
    {
        if (!_waiters.TryGetValue(requestId, out var waiter) || !waiter.Result.TrySetResult(message))
            return;
        waiter.CompletedAt = clock.GetUtcNow();
    }

    private sealed class Waiter
    {
        public TaskCompletionSource<string> Result { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public DateTimeOffset? CompletedAt { get; set; }
    }
}
