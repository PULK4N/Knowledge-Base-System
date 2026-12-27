using IdentityModule.Shared;
using TaskModule.Shared;
using ProjectModule.Shared;

namespace TaskModule.Domain;

public sealed class AgentTask
{
    public required TaskId Id { get; init; }
    public TaskId? ParentId { get; init; }
    public required UserId AgentId { get; init; }
    public required SandboxId SandboxId { get; init; }
    public bool IncludeEarlierResults { get; init; }
    public List<TaskId> Children { get; } = [];
    public required List<AgentAttempt> Attempts { get; init; }
    public AgentAttempt CurrentAttempt => Attempts[^1];
    public List<AgentTaskNote> Notes { get; } = [];
}
