namespace MemoryModule.Application.DTOs;

/// <summary>
/// A page of a conversation's chat text. Commentaries are the agent's progress
/// notes for the prompts of the returned messages, filled only when requested.
/// </summary>
public sealed record MemoryConversationTextResult(
    Guid MemoryId,
    int Offset,
    int Limit,
    int TotalCount,
    bool HasMore,
    List<MemoryConversationTextMessageDto> Messages,
    List<MemoryConversationCommentaryDto> Commentaries,
    long? InputTokens = null,
    long? CachedInputTokens = null,
    long? CacheWriteInputTokens = null,
    long? OutputTokens = null,
    long? ReasoningOutputTokens = null
)
{
    public long? TotalTokens => InputTokens + OutputTokens;
}
