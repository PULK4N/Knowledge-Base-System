using ProjectModule.Shared;

namespace ProjectModule.Domain.Models;

/// <summary>
/// A command a sandboxed agent may ask the host to run. The agent sends arguments that must match
/// <see cref="ArgsSchema"/>; <see cref="LuaScript"/> turns them into the shell script the runner runs.
/// </summary>
public sealed class HostAction
{
    public HostActionId Id { get; init; }

    /// <summary>Lowercase letters, digits, '_' and '-'; unique in the project.</summary>
    public string Name { get; set; } = string.Empty;

    public string Description { get; set; } = string.Empty;

    /// <summary>JSON Schema for the arguments.</summary>
    public string ArgsSchema { get; set; } = string.Empty;

    /// <summary>Defines <c>build(args, ctx)</c>, returning <c>{ shell, script }</c> or <c>nil, reason</c>.</summary>
    public string LuaScript { get; set; } = string.Empty;

    public ProjectPermissionId PermissionId { get; set; }

    public ActionWeight Weight { get; set; }

    public TimeSpan Timeout { get; set; }

    /// <summary>Compact the requesting thread once its turn ends, while the action runs.</summary>
    public bool AutoCompact { get; set; }

    /// <summary>Stop the requesting agent's turn right after it requests this action.</summary>
    public bool Interrupt { get; set; }

    /// <summary>Template returned by the tool when the request is accepted.</summary>
    public string ToolResponse { get; set; } = string.Empty;

    /// <summary>Template sent to the requesting thread when the action finishes.</summary>
    public string ResultMessage { get; set; } = string.Empty;
}
