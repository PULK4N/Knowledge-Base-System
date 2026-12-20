namespace SandboxModule.Shared;

/// <summary>
/// What the supervisor receives. <see cref="Kind"/> is <c>message</c> (no thread means a new thread),
/// <c>task</c> (an agent task to start or continue), <c>result</c> (a host action finished) or <c>compact</c>.
/// <see cref="AgentId"/> names the sandbox agent whose Codex process runs it.
/// </summary>
public sealed record AgentQueueMessage(
    string Kind,
    Guid? ThreadId,
    string? Text,
    Guid? RequestId
)
{
    public Guid? AgentId { get; init; }
    public Guid? MessageId { get; init; }
    public Guid? RootTaskId { get; init; }
    public Guid? TaskId { get; init; }

    public const string MessageKind = "message";
    public const string TaskKind = "task";
    public const string ResultKind = "result";
    public const string CompactKind = "compact";
}
