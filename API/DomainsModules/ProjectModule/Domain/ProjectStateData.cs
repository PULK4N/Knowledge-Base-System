using ProjectModule.Shared;
using EventSourcing.Shared.Models;
using ProjectModule.Domain.Models;

namespace ProjectModule.Domain;

public class ProjectStateData(AggregateId id) : ISharedStateData
{
    public AggregateId Id { get; init; } = id;
    public string ProjectName { get; set; } = string.Empty;
    public string ProjectDescription { get; set; } = string.Empty;
    public List<string> RepositoryPaths { get; set; } = [];
    public List<MemoryHistoryRecord> MemoryHistory { get; set; } = [];

    public bool IsDeleted { get; set; }
    public Dictionary<PolicyId, Policy> Policies { get; } = new Dictionary<PolicyId, Policy>();
    public List<TopicName> RelatedTopics { get; } = new List<TopicName>();
    public List<AggregateId> RelatedSkillIds { get; } = [];

    /// <summary>Review settings per linked skill; links written before review data have none.</summary>
    public Dictionary<AggregateId, ProjectSkillReview> SkillReviews { get; } = [];

    public Dictionary<ReviewLevel, ReviewModel> ReviewLevelModels { get; set; } = [];

    public Dictionary<ProposalNoteId, ProposalNote> ProposalNotes { get; } = [];

    /// <summary>The project's own permissions: ID used in code, key shown in the UI.</summary>
    public Dictionary<ProjectPermissionId, string> Permissions { get; } = [];

    /// <summary>
    /// Agent account ID to its granted permissions. The agent's account keeps the same grants,
    /// so deleting either side can clean up the other.
    /// </summary>
    public Dictionary<AggregateId, HashSet<ProjectPermissionId>> UserPermissions { get; } = [];

    /// <summary>Host runners create, update and remove this project's sandbox containers.</summary>
    public bool AutoCreateSandboxes { get; set; }

    /// <summary>Commands sandboxed agents may ask the host to run.</summary>
    public Dictionary<HostActionId, HostAction> HostActions { get; } = [];

    /// <summary>Agent containers: one agent account, one agent program, one repository each.</summary>
    public Dictionary<SandboxId, Sandbox> Sandboxes { get; } = [];

    /// <remarks>The administrator is never stored; callers pass it through on the executor.</remarks>
    public bool HasPermission(AggregateId userId, ProjectPermissionId permissionId) =>
        UserPermissions.TryGetValue(userId, out var permissionIds)
        && permissionIds.Contains(permissionId);
}
