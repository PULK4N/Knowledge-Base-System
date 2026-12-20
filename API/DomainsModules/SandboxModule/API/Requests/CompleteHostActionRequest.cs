using SandboxModule.Application.DTOs;
using SandboxModule.Shared;

namespace SandboxModule.API.Requests;

/// <summary><see cref="Request"/> is the run exactly as the runner received it.</summary>
public sealed record CompleteHostActionRequest(
    HostActionRequestDto Request,
    HostActionOutcome Outcome,
    int? ExitCode,
    List<string>? Files
);
