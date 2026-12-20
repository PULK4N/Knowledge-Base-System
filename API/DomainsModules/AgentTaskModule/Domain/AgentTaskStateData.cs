using EventSourcing.Shared.Models;
using ProjectModule.Shared;
using AgentTaskModule.Shared;

namespace AgentTaskModule.Domain;

/// <summary>One stream per assignment. The root task is created with the stream; children are added to it.</summary>
public sealed class AgentTaskStateData(AggregateId id) : ISharedStateData
{
    public AggregateId Id { get; init; } = id;
    public bool IsDeleted { get; set; }
    public SandboxId SandboxId { get; set; }
    public AgentTask Root { get; } = new();

    public AgentTask? Find(AgentTaskId taskId) =>
        Root.SelfAndDescendants().FirstOrDefault(task => task.Id == taskId);
}
