namespace MemoryModule.Application.DTOs;

/// <summary>
/// A session's prompts without tool calls or raw hook payloads, small enough
/// to fetch again after every live update.
/// </summary>
public sealed record MemoryLightConversationDto(
    Guid MemoryId,
    Guid ThreadId,
    string SessionTitle,
    string Summary,
    string? SandboxId,
    MemorySandboxTargetDto? SandboxTarget,
    Guid? TaskId,
    Guid? RootTaskId,
    List<MemoryTaskRootDto> TaskRoots,
    List<MemoryLightPromptDto> Prompts
);
