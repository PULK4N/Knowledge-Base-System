using ActionModule.Shared;
using ActionModule.Shared.Models;
using EventSourcing.Core;
using SandboxModule.Application.Tasks;
using SandboxModule.Domain.Events;

namespace SandboxModule.Application.Commands;

public sealed class AddTaskNoteCommand(StateMachineHandler handler, SandboxTasks tasks) : Command<bool>
{
    public Guid SessionId { get; set; }
    public string Content { get; set; } = "";

    public override Task<bool> IsAuthorized(Executor executor) =>
        Task.FromResult(executor is { SandboxSession: not null, IsSandboxSupervisor: false });

    public override Task<bool> CanExecute(Executor executor) =>
        Task.FromResult(SessionId != Guid.Empty && !string.IsNullOrWhiteSpace(Content));

    protected override async Task<bool> ExecuteInternal(Executor executor)
    {
        var task = await tasks.Caller(executor, SessionId) ?? throw new InvalidOperationException("No active task.");
        var batch = new TaskBatch(executor);
        batch.Add(task.TaskId, new TaskNoteAddedV1(Content));
        await batch.Save(handler);
        return true;
    }
}
