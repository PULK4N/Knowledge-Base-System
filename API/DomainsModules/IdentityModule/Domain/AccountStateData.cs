using EventSourcing.Shared.Models;
using ProjectModule.Shared;

namespace IdentityModule.Domain;

/// <summary>
/// One account: the single administrator, or an agent. Only the administrator has a password hash;
/// agents authenticate with session keys.
/// </summary>
public sealed class AccountStateData(AggregateId id) : ISharedStateData
{
    public AggregateId Id { get; init; } = id;
    public bool IsDeleted { get; set; }
    public bool IsCreated { get; set; }
    public bool IsAgent { get; set; }
    public string UserName { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public string PasswordHash { get; set; } = string.Empty;
    public bool IsAdministrator { get; set; }
    public List<string> Permissions { get; set; } = [];

    /// <summary>The model the agent's sandbox process runs on; empty means the runner's configured model.</summary>
    public string Model { get; set; } = string.Empty;

    /// <summary>The reasoning effort sent with each sandbox turn; empty means Codex's default.</summary>
    public string Reasoning { get; set; } = string.Empty;

    /// <summary>Project ID to the agent's permissions there; each project holds the same grants.</summary>
    public Dictionary<AggregateId, HashSet<ProjectPermissionId>> ProjectPermissions { get; set; } = [];
}
