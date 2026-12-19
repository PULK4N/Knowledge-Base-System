namespace MemoryModule.Application.DTOs;

/// <summary>
/// One prompt of a session. Messages are its hook records; Commentaries are
/// the agent's progress notes, kept apart because they have no hook record.
/// ToolCallCount, HookRecordCount and the number of commentaries are what the
/// web app compares to decide that a prompt changed.
/// </summary>
public sealed record MemoryLightPromptDto(
    Guid PromptId,
    DateTime PromptStartTimestamp,
    string? Model,
    long? InputTokens,
    long? CachedInputTokens,
    long? CacheWriteInputTokens,
    long? OutputTokens,
    long? ReasoningOutputTokens,
    List<MemoryLightMessageDto> Messages,
    List<MemoryCommentaryDto> Commentaries,
    int ToolCallCount,
    int HookRecordCount
);
