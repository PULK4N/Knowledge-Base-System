namespace PostgreSqlModule;

internal sealed class MemoryConversationCommentaryEntry
{
    public Guid MemoryAggregateId { get; set; }
    public Guid PromptId { get; set; }
    public string ItemId { get; set; } = string.Empty;
    public DateTime Timestamp { get; set; }
    public string Text { get; set; } = string.Empty;
}
