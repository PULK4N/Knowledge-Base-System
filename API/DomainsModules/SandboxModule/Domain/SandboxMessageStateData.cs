using EventSourcing.Shared.Models;
using IdentityModule.Shared;
using ProjectModule.Shared;

namespace SandboxModule.Domain;

/// <summary>A message the user sent to a sandbox agent: a new thread when there is no thread ID.</summary>
public sealed class SandboxMessageStateData(AggregateId id) : ISharedStateData
{
    public AggregateId Id { get; init; } = id;
    public bool IsCreated { get; set; }
    public bool IsDeleted { get; set; }
    public ProjectId ProjectId { get; set; }
    public SandboxId SandboxId { get; set; }
    public UserId AgentId { get; set; }
    public Guid? ThreadId { get; set; }
    public string Text { get; set; } = string.Empty;
    public DateTime SentAt { get; set; }
}
