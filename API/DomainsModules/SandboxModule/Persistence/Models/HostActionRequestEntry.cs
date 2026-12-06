using ProjectModule.Shared;
using SandboxModule.Shared;

namespace SandboxModule.Persistence.Models;

/// <summary>A host action request as the runner sees it; completed ones stay but are not listed.</summary>
public sealed class HostActionRequestEntry
{
    public required Guid RequestId { get; set; }
    public required Guid ProjectId { get; set; }
    public required string ActionName { get; set; }
    public required string RepositoryPath { get; set; }
    public required string Shell { get; set; }
    public required string Script { get; set; }
    public ActionWeight Weight { get; set; }
    public double TimeoutSeconds { get; set; }
    public HostActionRequestStatus Status { get; set; }
    public Guid? RunnerId { get; set; }
    public Guid AgentId { get; set; }
    public DateTime RequestedAt { get; set; }
    public long ProjectedOrderNumber { get; set; }
}
