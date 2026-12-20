using ActionModule.Shared;
using ActionModule.Shared.Models;
using System.Text.Json;
using EventSourcing.Shared.Models;
using ProjectModule.Shared;
using SandboxModule.Shared;
using SharedModule.DistributedMessaging.Publishing;

namespace SandboxModule.Application.Commands;

/// <summary>The administrator writes to a sandbox agent: a new thread, or a reply in an existing one.</summary>
public sealed class SendSandboxMessageCommand(
    IQueuePublisher publisher,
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
        Task.FromResult(ProjectId != Guid.Empty && SandboxId != Guid.Empty && !string.IsNullOrWhiteSpace(Text));

    protected override async Task<SandboxMessageSentResult> ExecuteInternal(Executor executor)
    {
        var project = await projects.Get(ProjectId)
            ?? throw new InvalidOperationException($"Project '{ProjectId}' does not exist.");
        if (!project.Sandboxes.TryGetValue(new SandboxId(SandboxId), out var sandbox))
            throw new InvalidOperationException($"The project has no sandbox '{SandboxId}'.");

        var thread = ThreadId == Guid.Empty ? null : ThreadId;
        var owner = thread is { } threadId
            ? (await projects.Session(threadId))?.AgentId
              ?? throw new InvalidOperationException("The session has no sandbox agent to reply to.")
            : project.SandboxConfiguration?.CoordinatorAgentId
              ?? throw new InvalidOperationException("Configure the project coordinator first.");

        var messageId = DatabaseFriendlyGuidGenerator.NewGuid();
        var message = new AgentQueueMessage(AgentQueueMessage.MessageKind, thread, Text, null)
        {
            AgentId = owner.Value,
            MessageId = messageId
        };
        await publisher.Send(AgentQueue.ForSandbox(SandboxId),
            JsonSerializer.Serialize(message, AgentQueueJson.Options), CancellationToken.None);

        return new SandboxMessageSentResult(messageId);
    }
}

public sealed record SandboxMessageSentResult(Guid MessageId);
