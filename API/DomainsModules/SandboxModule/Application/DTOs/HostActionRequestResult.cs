namespace SandboxModule.Application.DTOs;

/// <summary>
/// The tool's answer. <see cref="Message"/> is the action's rendered tool response when accepted,
/// or why the action's Lua or schema turned the arguments down. <see cref="Interrupt"/> tells the
/// plugin's post-tool-use hook to stop the agent's turn, with <see cref="Message"/> as the reason.
/// </summary>
public sealed record HostActionRequestResult(bool Accepted, Guid? RequestId, string Message, bool Interrupt);
