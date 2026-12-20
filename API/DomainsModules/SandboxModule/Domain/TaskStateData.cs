using EventSourcing.Shared.Models;
using IdentityModule.Shared;
using ProjectModule.Shared;
using SandboxModule.Shared;

namespace SandboxModule.Domain;

public sealed class TaskStateData(AggregateId id) : ISharedStateData
{
    public AggregateId Id { get; init; } = id;
    public TaskId TaskId => new(Id.Value);
    public bool IsDeleted { get; set; }
    public ProjectId ProjectId { get; set; }
    public SandboxId SandboxId { get; set; }
    public UserId AgentId { get; set; }
    public TaskId RootTaskId { get; set; }
    public TaskId? ParentTaskId { get; set; }
    public Guid? ThreadId { get; set; }
    public DateTime CreatedAt { get; set; }
    public int Attempt { get; set; }
    public string Prompt { get; set; } = "";
    public TaskPhase Phase { get; set; }
    public bool Terminal => Phase is TaskPhase.Completed or TaskPhase.Failed;
    public List<TaskId> Children { get; } = [];
    public Dictionary<TaskId, int> Outstanding { get; } = [];
    public Dictionary<Guid, TaskId> Results { get; } = [];
    public List<TaskOutcome> History { get; } = [];
    public List<TaskNote> Notes { get; } = [];
    public Guid? ExecutionId { get; set; }
    public Guid? ProcessingResultId { get; set; }
    public bool Delegated { get; set; }
    public Dictionary<Guid, bool> FinishedExecutions { get; } = [];

    public bool HasPendingWork => Outstanding.Count > 0 || Results.Keys.Any(id => id != ProcessingResultId);
}
