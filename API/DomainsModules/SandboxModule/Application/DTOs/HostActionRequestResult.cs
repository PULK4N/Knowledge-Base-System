namespace SandboxModule.Application.DTOs;

/// <summary>
/// The tool's answer. <see cref="Message"/> is the action's rendered tool response when accepted,
/// or why the action's Lua or schema turned the arguments down.
/// </summary>
public sealed record HostActionRequestResult(bool Accepted, Guid? RequestId, string Message);
