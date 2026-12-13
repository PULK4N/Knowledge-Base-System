namespace MemoryModule.Application.DTOs;

public sealed record MemoryPromptHookDto(
    int HookIndex,
    string HookEventName,
    string PayloadJson
);
