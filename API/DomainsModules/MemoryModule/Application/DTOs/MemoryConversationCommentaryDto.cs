namespace MemoryModule.Application.DTOs;

/// <summary>
/// A progress note the agent wrote during a prompt of a conversation. It is
/// returned apart from the conversation's messages because it has no hook
/// record.
/// </summary>
public sealed record MemoryConversationCommentaryDto(
    Guid PromptId,
    string ItemId,
    DateTime Timestamp,
    string Text
);
