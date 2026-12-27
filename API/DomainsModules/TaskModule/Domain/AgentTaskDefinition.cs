using TaskModule.Shared;
using IdentityModule.Shared;
using ProjectModule.Shared;

namespace TaskModule.Domain;

/// <summary>A chat coordinator already has a thread. A predefined agent starts from a prompt.</summary>
public sealed record AgentTaskDefinition(
    TaskId Id, SandboxId SandboxId, UserId AgentId, string? Prompt, Guid? ThreadId)
{
    public bool IncludeEarlierResults { get; init; }
}
