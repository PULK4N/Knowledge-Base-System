using EventSourcing.Shared.Models;
using IdentityModule.Shared;
using ProjectModule.Shared;
using SandboxModule.Shared;

namespace SandboxModule.Domain;

/// <summary>
/// One run of a host action: what the agent asked for, the script it was built into, and how it
/// ended. The script and the result template are copied in, so later edits to the action never
/// change a request that is already queued.
/// </summary>
public sealed class HostActionRequestStateData(AggregateId id) : ISharedStateData
{
    public AggregateId Id { get; init; } = id;
    public bool IsCreated { get; set; }
    public bool IsDeleted { get; set; }
    public HostActionRequestStatus Status { get; set; }

    public SandboxId? SandboxId { get; set; }
    public ProjectId ProjectId { get; set; }
    public HostActionId ActionId { get; set; }
    public string ActionName { get; set; } = string.Empty;
    public string Args { get; set; } = "{}";
    public string Shell { get; set; } = string.Empty;
    public string Script { get; set; } = string.Empty;
    public string RepositoryPath { get; set; } = string.Empty;
    public UserId AgentId { get; set; }

    /// <summary>The agent's session; for Codex this is the thread the result goes back to.</summary>
    public Guid SessionId { get; set; }

    public ActionWeight Weight { get; set; }
    public TimeSpan Timeout { get; set; }
    public bool AutoCompact { get; set; }
    public string ResultMessage { get; set; } = string.Empty;
    public DateTime RequestedAt { get; set; }

    public UserId RunnerId { get; set; }
    public DateTime? ClaimedAt { get; set; }

    public HostActionOutcome? Outcome { get; set; }
    public int? ExitCode { get; set; }
    public double DurationSeconds { get; set; }

    /// <summary>The output folder as the container sees it, e.g. /workspace/.sandbox/build_&lt;id&gt;/.</summary>
    public string OutputDir { get; set; } = string.Empty;

    public List<string> Files { get; set; } = [];
    public DateTime? CompletedAt { get; set; }
}
