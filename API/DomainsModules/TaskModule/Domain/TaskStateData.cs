using ProjectModule.Shared;
using EventSourcing.Shared.Models;
using TaskModule.Shared;

namespace TaskModule.Domain;

/// <summary>One stream per assignment. Steps order the work; delegated children belong to their parent agent.</summary>
public sealed class TaskStateData(AggregateId id) : ISharedStateData
{
    public AggregateId Id { get; init; } = id;
    public bool IsDeleted { get; set; }
    public ProjectId ProjectId { get; set; }
    public string Name { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public TaskRunStatus Status { get; set; }
    /// <summary>One-based for sequences. Chats and sequences waiting to start have no active step.</summary>
    public int CurrentStepNumber { get; set; }
    public List<TaskStep> Steps { get; } = [];
    public Dictionary<TaskId, AgentTask> Agents { get; } = [];
    public Dictionary<TaskId, ScriptTask> Scripts { get; } = [];
}
