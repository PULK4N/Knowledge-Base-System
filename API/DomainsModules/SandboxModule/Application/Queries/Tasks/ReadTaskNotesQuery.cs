using ActionModule.Shared;
using ActionModule.Shared.Models;
using SandboxModule.Application.DTOs;
using SandboxModule.Application.Tasks;
using SandboxModule.Shared;

namespace SandboxModule.Application.Queries;

public sealed class ReadTaskNotesQuery(SandboxTasks tasks) : Query<List<TaskNotesDto>>
{
    public Guid SessionId { get; set; }
    public Guid TaskId { get; set; }
    public bool IncludeDescendants { get; set; }

    public override Task<bool> IsAuthorized(Executor executor) =>
        Task.FromResult(executor is { SandboxSession: not null, IsSandboxSupervisor: false });

    protected override async Task<List<TaskNotesDto>> ExecuteInternal(Executor executor)
    {
        var caller = await tasks.Caller(executor, SessionId) ?? throw new UnauthorizedAccessException();
        var target = await tasks.Scoped(new TaskId(TaskId), executor.SandboxSession!);
        await tasks.RequireDescendant(caller, target);
        if (!IncludeDescendants)
            return [new TaskNotesDto(TaskId, target.Notes)];
        var groups = new List<TaskNotesDto>();
        await foreach (var task in tasks.Branch(target))
            groups.Add(new TaskNotesDto(task.Id.Value, task.Notes));
        return groups;
    }
}
