using System.Text.Json;
using ProjectModule.Shared;

namespace SandboxModule.Application.DTOs;

/// <summary>
/// What an agent needs to call one host action. <see cref="Interrupt"/> is whether the agent's own
/// turn stops after it requests the action. The Lua script and the templates stay with the
/// administrator.
/// </summary>
public sealed record HostActionDto(
    string Name,
    string Description,
    JsonElement ArgsSchema,
    ActionWeight Weight,
    TimeSpan Timeout,
    bool AutoCompact,
    bool Interrupt
);
