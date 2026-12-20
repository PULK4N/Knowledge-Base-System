using ActionModule.Shared;
using ActionModule.Shared.Models;
using SandboxModule.Application.DTOs;
using SandboxModule.Application.Tasks;
using EventSourcing.Core;
using SandboxModule.Domain.Events;
using SandboxModule.Shared;

namespace SandboxModule.Application.Commands;

public sealed class BindTaskCommand(StateMachineHandler handler, SandboxTasks tasks, SandboxProjects projects) : Command<bool>
{
    public TaskDispatch Dispatch { get; set; } = null!;

    public override Task<bool> IsAuthorized(Executor executor) =>
        Task.FromResult(executor is { SandboxSession: not null, IsSandboxSupervisor: true });

    protected override async Task<bool> ExecuteInternal(Executor executor)
    {
        var request = Dispatch;
        if (request.ThreadId is not { } thread || request.TaskId is not { } id)
            throw new InvalidOperationException("A task and thread are required.");
        var task = await tasks.Scoped(new TaskId(id), executor.SandboxSession!);
        if (request.AgentId != task.AgentId.Value || task.Attempt != request.Attempt ||
            task.ExecutionId != request.ExecutionId)
            throw new UnauthorizedAccessException();
        if (task.ThreadId is { } existing)
            return existing == thread;
        var memory = await tasks.Memory(thread);
        var runtime = await projects.Runtime(task.SandboxId);
        if (memory?.TaskId is not null || runtime is null ||
            (runtime.ThreadOwners.TryGetValue(thread, out var owner) && owner != task.AgentId))
            return false;
        var batch = new TaskBatch(executor);
        batch.Add(task.TaskId, new TaskThreadBoundV1(request.ExecutionId, thread));
        batch.Runtime(new SandboxThreadAssignedV1(thread, task.AgentId));
        batch.Assign(memory, thread, task.TaskId, task.RootTaskId);
        await batch.Save(handler);
        return true;
    }
}
