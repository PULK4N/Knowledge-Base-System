namespace HookModule.Application.DTOs;

public sealed record LuaHookListItemDto(Guid Id, string Name, string EventName, bool IsEnabled, DateTime UpdatedAt);
