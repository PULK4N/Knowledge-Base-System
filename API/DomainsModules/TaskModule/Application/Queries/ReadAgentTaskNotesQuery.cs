using ActionModule.Shared;
using ActionModule.Shared.Models;
using TaskModule.Application.DTOs;
using TaskModule.Domain;
using TaskModule.Shared;

namespace TaskModule.Application.Queries;

/// <summary>Notes of the caller's own task or one of its descendants.</summary>
public sealed class ReadAgentTaskNotesQuery(CallerSessions callers) : Query<List<AgentTaskNotesDto>>
{
    public Guid SessionId { get; set; }
    public Guid TaskId { get; set; }
    public bool IncludeDescendants { get; set; }

    public override Task<bool> IsAuthorized(Executor executor) =>
        Task.FromResult(executor is { SandboxSession: not null, IsSandboxSupervisor: false });

    public override Task<bool> CanExecute(Executor executor) =>
        Task.FromResult(SessionId != Guid.Empty && TaskId != Guid.Empty);

    protected override async Task<List<AgentTaskNotesDto>> ExecuteInternal(Executor executor)
    {
        var caller = await callers.ResolveWithTask(executor, SessionId);
        var taskStateData = caller.TaskStateData!;
        var target = AgentTaskHierarchy.SelfAndDescendants(taskStateData, caller.Task!)
            .FirstOrDefault(task => task.Id == new TaskId(TaskId))
            ?? throw new UnauthorizedAccessException("Only your task and its descendants are visible.");
        var tasks = IncludeDescendants ? AgentTaskHierarchy.SelfAndDescendants(taskStateData, target) : [target];
        return tasks.Select(task => new AgentTaskNotesDto(task.Id.Value, task.Notes)).ToList();
    }
}
