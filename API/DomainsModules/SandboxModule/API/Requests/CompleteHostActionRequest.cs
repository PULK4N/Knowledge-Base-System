using SandboxModule.Shared;

namespace SandboxModule.API.Requests;

public sealed record CompleteHostActionRequest(
    HostActionOutcome Outcome,
    int? ExitCode,
    double DurationSeconds,
    List<string>? Files
);
