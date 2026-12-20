namespace SandboxModule.Application.DTOs;

/// <summary>What a wait returns: the rendered result message, or not completed when the wait time ran out first.</summary>
public sealed record HostActionWaitResult(bool Completed, string? Message);
