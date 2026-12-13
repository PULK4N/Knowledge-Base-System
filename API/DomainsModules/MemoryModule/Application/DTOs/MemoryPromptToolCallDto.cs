namespace MemoryModule.Application.DTOs;

public sealed record MemoryPromptToolCallDto(
    int ToolCallIndex,
    string ToolName,
    string ToolUseId,
    string Description,
    string PayloadJson
);
