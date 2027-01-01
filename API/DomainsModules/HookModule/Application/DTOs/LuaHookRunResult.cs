namespace HookModule.Application.DTOs;

public sealed record LuaHookLogLine(string Level, string Message);

/// <param name="Error">Why the run failed; null when it succeeded.</param>
public sealed record LuaHookRunResult(bool Succeeded, string? Error, double DurationMs, List<LuaHookLogLine> Log);
