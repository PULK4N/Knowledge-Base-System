namespace MemoryModule.Application.DTOs;

/// <summary>
/// A progress note the agent wrote during a prompt, before its final answer.
/// It is returned apart from the prompt's hook messages because it has no hook
/// record.
/// </summary>
public sealed record MemoryCommentaryDto(
    string ItemId,
    DateTime Timestamp,
    string Text
);
