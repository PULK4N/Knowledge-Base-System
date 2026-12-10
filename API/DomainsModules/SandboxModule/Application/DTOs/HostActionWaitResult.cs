using SandboxModule.Shared;

namespace SandboxModule.Application.DTOs;

/// <summary>
/// What a wait returns: the rendered result message when the request completed, or its current
/// status when the wait time ran out first.
/// </summary>
public sealed record HostActionWaitResult(bool Completed, HostActionRequestStatus Status, string? Message);
