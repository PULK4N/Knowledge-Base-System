namespace SandboxModule.Shared;

/// <summary>
/// What the supervisor receives. <see cref="Kind"/> is <c>message</c> (from the user; no thread
/// means a new thread), <c>result</c> (a host action finished) or <c>compact</c>.
/// </summary>
public sealed record AgentQueueMessage(
    string Kind,
    Guid? ThreadId,
    string? Text,
    Guid? RequestId
)
{
    public Guid? TaskId { get; init; }
    public int? Attempt { get; init; }
    public Guid? ResultId { get; init; }
    public Guid? AgentId { get; init; }
    public Guid? MessageId { get; init; }

    public const string MessageKind = "message";
    public const string ResultKind = "result";
    public const string CompactKind = "compact";
}
