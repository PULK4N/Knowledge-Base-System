using ActionModule.Shared;
using ActionModule.Shared.Models;
using EventSourcing.Core;
using EventSourcing.Shared.Models;
using IdentityModule.Shared;
using MemoryModule.Domain.Events;
using MemoryModule.Domain.Models;
using ProjectModule.Application.Exceptions;
using ProjectModule.Application.Sandboxes;
using ProjectModule.Domain;
using ProjectModule.Shared;
using SharedModule.Constants;

namespace ProjectModule.Application.Commands;

/// <summary>
/// The administrator writes to a sandbox agent: a new session, or a message in an existing one. The sandbox gets
/// the text at once; it never waits in the agent's queue.
/// </summary>
public sealed class SendSandboxMessageCommand(
    StateMachineHandler handler,
    ISandboxServer server,
    SandboxProjects projects
) : Command<SandboxMessageSentResult>
{
    public Guid ProjectId { get; set; }
    public Guid SandboxId { get; set; }

    /// <summary>Missing for a new session with the project's coordinator.</summary>
    public Guid? ThreadId { get; set; }

    public string Text { get; set; } = string.Empty;

    /// <summary>Stop the running turn first instead of adding the text to it.</summary>
    public bool Interrupt { get; set; }

    public override Task<bool> IsAuthorized(Executor executor) =>
        Task.FromResult(executor.IsAdministrator);

    public override Task<bool> CanExecute(Executor executor) =>
        Task.FromResult(ProjectId != Guid.Empty && SandboxId != Guid.Empty && !string.IsNullOrWhiteSpace(Text));

    protected override async Task<SandboxMessageSentResult> ExecuteInternal(Executor executor)
    {
        var project = await projects.WithSandbox(ProjectId, SandboxId);
        var sandboxId = new SandboxId(SandboxId);
        if (ThreadId is { } threadId && threadId != Guid.Empty)
        {
            var session = await projects.SessionIn(sandboxId, threadId);
            await server.Send(sandboxId, session.AgentId!.Value, threadId, Text, Interrupt, CancellationToken.None);
            return new SandboxMessageSentResult(session.Id.Value, null);
        }

        return await StartSession(executor, project, sandboxId);
    }

    private async Task<SandboxMessageSentResult> StartSession(
        Executor executor, ProjectStateData project, SandboxId sandboxId)
    {
        var agentId = project.SandboxConfiguration?.CoordinatorAgentId
            ?? throw new InvalidOperationException("Configure the project coordinator first.");
        var threadId = await server.StartThread(sandboxId, agentId, CancellationToken.None);
        var memoryId = AggregateId.New();
        // Before the text is sent, so the agent's first hook finds the session.
        await handler.ExecuteEvents([
            EventPayload.Create(executor.Id, memoryId, StateMachineIds.Memory,
                new SandboxSessionStartedV1(new ThreadId(threadId), new ProjectId(ProjectId), sandboxId, agentId)),
            EventPayload.Create(executor.Id, MemoryModule.Domain.MemoryAggregateIds.SessionAggregateMap, StateMachineIds.SessionAggregateMap,
                new SessionAggregateMapAddedV1(new ThreadId(threadId), memoryId))
        ]);

        try
        {
            await server.Send(sandboxId, agentId, threadId, Text, false, CancellationToken.None);
            return new SandboxMessageSentResult(memoryId.Value, null);
        }
        catch (SandboxServerException error)
        {
            // The session exists, so the user can open it and send again.
            return new SandboxMessageSentResult(memoryId.Value, error.Message);
        }
    }
}

/// <summary><paramref name="Error"/> says why the first text of a new session did not reach the agent.</summary>
public sealed record SandboxMessageSentResult(Guid SessionId, string? Error);
