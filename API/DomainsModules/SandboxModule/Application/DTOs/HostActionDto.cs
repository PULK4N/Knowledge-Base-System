using System.Text.Json;

namespace SandboxModule.Application.DTOs;

/// <summary>
/// What an agent needs to call one host action: its name, full description and the JSON Schema of
/// its arguments.
/// How the action runs (weight, timeout, compacting, interrupting) and its Lua script stay with the
/// server and the runner.
/// </summary>
public sealed record HostActionDto(string Name, string Description, JsonElement ArgsSchema);
