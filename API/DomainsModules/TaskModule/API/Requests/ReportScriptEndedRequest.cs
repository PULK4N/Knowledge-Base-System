using TaskModule.Application.DTOs;

namespace TaskModule.API.Requests;

/// <summary><see cref="ExitCode"/> is missing when the script never finished on its own.</summary>
public sealed record ReportScriptEndedRequest(ScriptOutcome Outcome, int? ExitCode, string Output);
