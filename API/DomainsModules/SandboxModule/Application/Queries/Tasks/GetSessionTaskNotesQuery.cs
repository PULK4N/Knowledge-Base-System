using ActionModule.Shared;
using ActionModule.Shared.Models;
using SandboxModule.Application.DTOs;
using SandboxModule.Application.Tasks;
using SandboxModule.Shared;

namespace SandboxModule.Application.Queries;

public sealed class GetSessionTaskNotesQuery(SandboxTasks tasks) : Query<TaskNotesDto>
{
    public Guid TaskId { get; set; }

    public override Task<bool> IsAuthorized(Executor executor) =>
        Task.FromResult(executor.IsAdministrator);

    public override Task<bool> CanExecute(Executor executor) =>
        Task.FromResult(TaskId != Guid.Empty);

    protected override async Task<TaskNotesDto> ExecuteInternal(Executor executor)
    {
        var task = await tasks.Get(new TaskId(TaskId));
        return new TaskNotesDto(TaskId, task.Notes);
    }
}
