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
    public SandboxConfiguration? SandboxConfiguration { get; set; }

    // The legacy fields allow replay up to the reset event without inventing a coordinator.
    private readonly Dictionary<SandboxId, Sandbox> _legacySandboxes = [];
    private bool _legacyAutoCreate;
    public bool AutoCreateSandboxes
    {
        get => SandboxConfiguration?.AutoCreateSandboxes ?? _legacyAutoCreate;
        set
        {
            if (SandboxConfiguration is { } configuration)
                configuration.AutoCreateSandboxes = value;
            else
                _legacyAutoCreate = value;
        }
    }

    public void ResetLegacySandboxes()
    {
        _legacySandboxes.Clear();
        _legacyAutoCreate = false;
    }

    /// <summary>Commands sandboxed agents may ask the host to run.</summary>
    public Dictionary<HostActionId, HostAction> HostActions { get; } = [];

    public Dictionary<SandboxId, Sandbox> Sandboxes => SandboxConfiguration?.Sandboxes ?? _legacySandboxes;

    /// <remarks>The administrator is never stored; callers pass it through on the executor.</remarks>
    public bool HasPermission(AggregateId userId, ProjectPermissionId permissionId) =>
        UserPermissions.TryGetValue(userId, out var permissionIds)
        && permissionIds.Contains(permissionId);
}
