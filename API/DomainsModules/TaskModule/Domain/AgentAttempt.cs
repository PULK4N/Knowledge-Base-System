namespace TaskModule.Domain;

/// <summary>A follow-up has its own response and acknowledgement even when it reuses the previous thread.</summary>
public sealed class AgentAttempt
{
    public string? Prompt { get; init; }
    public Guid? ThreadId { get; set; }
    public bool IsCompleted { get; set; }
    public bool IsResultHandledByParent { get; set; }
    public string? Response { get; set; }
}
