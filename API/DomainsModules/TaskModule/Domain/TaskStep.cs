using TaskModule.Shared;

namespace TaskModule.Domain;

/// <summary>Work in the same step can start together.</summary>
public sealed class TaskStep
{
    public List<TaskId> AgentIds { get; init; } = [];
    public List<TaskId> ScriptIds { get; init; } = [];
}
