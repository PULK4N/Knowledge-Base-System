using ActionModule.Shared;
using ActionModule.Shared.Models;
using EventSourcing.Core;
using IdentityModule.Shared;
using ProjectModule.Shared;
using SandboxModule.Application.DTOs;
using SandboxModule.Application.Tasks;
using SandboxModule.Domain;
using SandboxModule.Domain.Events;
using SandboxModule.Shared;

namespace SandboxModule.Application.Commands;

public sealed class ClaimTaskCommand(
    StateMachineHandler handler, SandboxTasks tasks, SandboxProjects projects, AgentResultFormatter results
) : Command<TaskClaim>
{
    private static readonly TaskClaim Discard = new(false, null, null, null, null);

    public TaskDispatch Dispatch { get; set; } = null!;

    public override Task<bool> IsAuthorized(Executor executor) =>
        Task.FromResult(executor is { SandboxSession: not null, IsSandboxSupervisor: true });

    protected override async Task<TaskClaim> ExecuteInternal(Executor executor)
    {
        var session = executor.SandboxSession!;
        var runtime = await projects.Runtime(session.SandboxId);
        var agent = new UserId(Dispatch.AgentId);
        if (runtime is null || !runtime.ReadyAgents.Contains(agent) || Dispatch.ExecutionId == Guid.Empty)
            throw new UnauthorizedAccessException();

        var task = await ResolveTask(session, runtime, agent);
        if (task is null)
            return new TaskClaim(true, null, null, Dispatch.ThreadId, null);
        if (task.AgentId != agent || (Dispatch.ThreadId.HasValue && Dispatch.ThreadId != task.ThreadId))
            throw new UnauthorizedAccessException();
        if (!CanClaim(task))
            return Discard;

        var input = Dispatch.ResultId is { } resultId ? await results.Format(task, resultId)
            : Dispatch.TaskId.HasValue ? task.Prompt : null;
        if (task.ExecutionId is null)
        {
            var batch = new TaskBatch(executor);
            batch.Add(task.TaskId, new TaskClaimedV1(task.Attempt, Dispatch.ExecutionId, Dispatch.ResultId));
            batch.Runtime(new SandboxExecutionChangedV1(task.TaskId, Dispatch.ExecutionId));
            await batch.Save(handler);
        }
        return new TaskClaim(true, task.Id.Value, task.Attempt, task.ThreadId, input);
    }

    private async Task<TaskStateData?> ResolveTask(SandboxSession session, SandboxRuntimeStateData runtime, UserId agent)
    {
        if (Dispatch.TaskId is { } requested)
            return await tasks.Scoped(new TaskId(requested), session);

        if (Dispatch.ThreadId is not { } thread || runtime.ThreadOwners.GetValueOrDefault(thread) != agent)
            throw new UnauthorizedAccessException();

        if ((await tasks.Memory(thread))?.TaskId is not { } current)
            return null;
        var task = await tasks.Scoped(current, session);
        return task.Terminal || task.Phase == TaskPhase.Queued ? null : task;
    }

    private bool CanClaim(TaskStateData task)
    {
        if (task.Terminal || task.FinishedExecutions.ContainsKey(Dispatch.ExecutionId))
            return false;
        if (Dispatch.TaskId.HasValue && task.Attempt != Dispatch.Attempt)
            return false;
        if (task.ExecutionId is { } active)
            return active == Dispatch.ExecutionId && Dispatch.ResultId == task.ProcessingResultId;
        if (Dispatch.ResultId is { } result)
            return task.Results.ContainsKey(result);

        return !Dispatch.TaskId.HasValue || task.Phase == TaskPhase.Queued;
    }
}
