namespace MemoryModule.Application.DTOs;

public sealed record MemoryLightMessageDto(
    int HookIndex,
    string HookEventName,
    string Role,
    string Text
);
