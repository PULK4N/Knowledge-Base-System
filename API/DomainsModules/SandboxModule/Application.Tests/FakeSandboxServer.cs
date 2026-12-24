using IdentityModule.Shared;
using ProjectModule.Application.Sandboxes;
using ProjectModule.Shared;

namespace SandboxModule.Application.Tests;

/// <summary>Records what a sandbox was asked, and fails with <see cref="Failure"/> when it is set.</summary>
internal sealed class FakeSandboxServer : ISandboxServer
{
    public Guid NewThreadId { get; } = Guid.NewGuid();
    public List<string> Calls { get; } = [];
    public Exception? Failure { get; set; }

    /// <summary>Runs before a text is accepted, to look at what was stored by then.</summary>
    public Func<Task>? OnSend { get; set; }

    public Task<Guid> StartThread(SandboxId sandboxId, UserId agentId, CancellationToken cancellationToken)
    {
        Calls.Add($"start {sandboxId.Value} {agentId.Value}");
        return Task.FromResult(NewThreadId);
    }

    public async Task Send(SandboxId sandboxId, UserId agentId, Guid threadId, string text, bool interrupt,
        CancellationToken cancellationToken)
    {
        if (OnSend is not null)
            await OnSend();
        Record($"send {sandboxId.Value} {agentId.Value} {threadId} {text} {interrupt}");
    }

    public Task Stop(SandboxId sandboxId, UserId agentId, Guid threadId, CancellationToken cancellationToken)
    {
        Record($"stop {sandboxId.Value} {agentId.Value} {threadId}");
        return Task.CompletedTask;
    }

    private void Record(string call)
    {
        Calls.Add(call);
        if (Failure is not null)
            throw Failure;
    }
}
