using IdentityModule.Shared;
using AgentTaskModule.Shared;

namespace AgentTaskModule.Domain;

/// <summary>One node of the assignment tree. The root has no parent and belongs to the coordinator's session.</summary>
public sealed class AgentTask
{
    public AgentTaskId Id { get; set; }
    public AgentTaskId? ParentId { get; set; }
    public UserId AgentId { get; set; }
    public Guid? ThreadId { get; set; }
    public bool IsCompleted { get; set; }
    public bool IsResultHandledByParent { get; set; }
    public string? Response { get; set; }
    public Dictionary<AgentTaskId, AgentTask> Children { get; } = [];
    public List<AgentTaskNote> Notes { get; } = [];

    public bool HasUnfinishedChildren =>
        Children.Values.Any(child => !child.IsCompleted || !child.IsResultHandledByParent);

    /// <summary>This task and every descendant, parents before their children.</summary>
    public IEnumerable<AgentTask> SelfAndDescendants() =>
        Children.Values.SelectMany(child => child.SelfAndDescendants()).Prepend(this);
}
