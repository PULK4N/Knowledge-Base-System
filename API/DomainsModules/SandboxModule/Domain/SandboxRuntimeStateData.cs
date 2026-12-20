using EventSourcing.Shared.Models;
using IdentityModule.Shared;
using SandboxModule.Shared;

namespace SandboxModule.Domain;

/// <summary>One stream per sandbox. Thread ownership survives supervisor restarts.</summary>
public sealed class SandboxRuntimeStateData(AggregateId id) : ISharedStateData
{
    public AggregateId Id { get; init; } = id;
    public bool IsDeleted { get; set; }
    public Dictionary<TaskId, Guid> Executions { get; } = [];
    public HashSet<UserId> ReadyAgents { get; set; } = [];
    public Dictionary<Guid, UserId> ThreadOwners { get; } = [];
}
