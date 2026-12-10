using ProjectModule.Shared;

namespace ProjectModule.API.Requests;

public sealed record HostActionRequest(
    string Name,
    string? Description,
    string? ArgsSchema,
    string LuaScript,
    Guid PermissionId,
    ActionWeight Weight,
    int TimeoutMinutes,
    int TimeoutSeconds,
    bool AutoCompact,
    bool Interrupt,
    string? ToolResponse,
    string? ResultMessage
);
