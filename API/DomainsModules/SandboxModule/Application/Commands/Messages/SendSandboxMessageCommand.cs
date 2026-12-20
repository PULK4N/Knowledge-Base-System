using ActionModule.Shared;
using ActionModule.Shared.Models;
using EventSourcing.Core;
using EventSourcing.Shared.Models;
using ProjectModule.Shared;
using SandboxModule.Domain.Events;
using SharedModule.Constants;

namespace SandboxModule.Application.Commands;

/// <summary>The administrator writes to a sandbox agent: a new thread, or a reply in an existing one.</summary>
public sealed class SendSandboxMessageCommand(
    StateMachineHandler stateMachineHandler,
    SandboxProjects projects
) : Command<SandboxMessageSentResult>
{
    public Guid ProjectId { get; set; }
    public Guid SandboxId { get; set; }
    public Guid? ThreadId { get; set; }
    public string Text { get; set; } = string.Empty;

    public override Task<bool> IsAuthorized(Executor executor) =>
        Task.FromResult(executor.IsAdministrator);

    public override Task<bool> CanExecute(Executor executor) =>
        Task.FromResult(ProjectId != Guid.Empty && SandboxId != Guid.Empty);

    protected override async Task<SandboxMessageSentResult> ExecuteInternal(Executor executor)
    {
        var project = await projects.Get(ProjectId)
            ?? throw new InvalidOperationException($"Project '{ProjectId}' does not exist.");
        if (!project.Sandboxes.TryGetValue(new SandboxId(SandboxId), out var sandbox))
            throw new InvalidOperationException($"The project has no sandbox '{SandboxId}'.");

        var messageId = DatabaseFriendlyGuidGenerator.NewGuid();
        await stateMachineHandler.ExecuteEvents(EventPayload.Create(
            executor.Id,
            AggregateId.FromDatabaseGuid(messageId),
            StateMachineIds.SandboxMessage,
            new SandboxMessageSentV1(
                new ProjectId(ProjectId), sandbox.Id, project.SandboxConfiguration?.CoordinatorAgentId ?? sandbox.AgentId,
                ThreadId == Guid.Empty ? null : ThreadId, Text)
        ));

        return new SandboxMessageSentResult(messageId);
    }
}

public sealed record SandboxMessageSentResult(Guid MessageId);
