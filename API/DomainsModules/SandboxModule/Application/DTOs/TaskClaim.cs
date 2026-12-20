namespace SandboxModule.Application.DTOs;

public sealed record TaskClaim(bool Accepted, Guid? TaskId, int? Attempt, Guid? ThreadId, string? Input);
