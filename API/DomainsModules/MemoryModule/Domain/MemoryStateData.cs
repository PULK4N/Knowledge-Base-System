using System.Text.Json.Serialization;
using EventSourcing.Shared.Models;
using MemoryModule.Domain.Models;
using ProjectModule.Shared;
using AgentTaskModule.Shared;
using IdentityModule.Shared;

namespace MemoryModule.Domain;

public sealed class MemoryStateData(AggregateId id) : ISharedStateData
{
    public AggregateId Id { get; init; } = id;
    public bool IsDeleted { get; set; }
    public ThreadId ThreadId { get; set; }
    public ProjectId? ProjectId { get; set; }
    public SandboxId? SandboxId { get; set; }
    /// <summary>The sandbox agent whose Codex process owns this session.</summary>
    public UserId? AgentId { get; set; }
    public AgentTaskId? TaskId { get; set; }
    public AgentTaskId? RootTaskId { get; set; }
    /// <summary>Every assignment this session took part in, by root task, with the time it joined.</summary>
    public Dictionary<AgentTaskId, DateTime> RootTaskAssignments { get; } = [];
    public string SessionTitle { get; set; } = string.Empty;
    public Dictionary<PromptId, ChatPrompt> ChatPrompts { get; set; } = [];
    public ChatSummary ChatSummary { get; set; } = new();

    /// <summary>
    /// Every summary added to the session, oldest first. <see cref="ChatSummary"/>
    /// keeps the latest one.
    /// </summary>
    public List<ChatSummary> ChatSummaries { get; set; } = [];

    public HashSet<MemoryRelatedEntity> RelatedEntities { get; set; } = [];
    public List<MemoryRelation> Relations { get; set; } = [];
}
