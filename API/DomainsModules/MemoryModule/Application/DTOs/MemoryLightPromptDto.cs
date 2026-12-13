namespace MemoryModule.Application.DTOs;

/// <summary>
/// One prompt of a session. ToolCallCount and HookRecordCount are what the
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
    int ToolCallCount,
    int HookRecordCount
);
