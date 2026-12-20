using ActionModule.Shared.Models;
using EventSourcing.Core;
using SandboxModule.Application.DTOs;
using SandboxModule.Domain;
using SandboxModule.Domain.Events;
using SandboxModule.Shared;

namespace SandboxModule.Application.Tasks;

public sealed class TaskCompletion(StateMachineHandler handler, SandboxTasks tasks)
{
    /// <summary>Returns whether this turn successfully delegated and requires compaction.</summary>
    public async Task<bool> Finish(Executor executor, TaskTurnReport report)
    {
        var request = report.Dispatch;
        var session = executor.SandboxSession!;
        var id = request.TaskId is { } explicitId ? new TaskId(explicitId)
            : request.ThreadId is { } thread ? (await tasks.Memory(thread))?.TaskId : null;
        if (id is null)
            return false;
        var task = await tasks.Scoped(id.Value, session);
        // A coordinator can start this turn as ordinary chat and acquire its first task inside the turn.
        var execution = request.TaskId.HasValue ? request.ExecutionId : report.TurnId.GetValueOrDefault();
        if (task.AgentId.Value != request.AgentId || (task.ThreadId.HasValue && task.ThreadId != request.ThreadId) ||
            (request.TaskId.HasValue && request.Attempt != task.Attempt))
            return false;
        if (task.FinishedExecutions.TryGetValue(execution, out var compact))
            return compact;
        if (task.ExecutionId != execution || task.ProcessingResultId != request.ResultId)
            return false;

        var phase = Outcome(task, report);
        var resultId = Guid.NewGuid();
        var batch = new TaskBatch(executor);
        batch.Add(task.TaskId, new TaskTurnEndedV1(execution, report.TurnId, phase,
            report.Failure ?? report.Answer ?? "", resultId));
        batch.Runtime(new SandboxExecutionChangedV1(task.TaskId, null));
        if (phase != TaskPhase.Waiting)
        {
            if (task.ParentTaskId is { } parent)
                batch.Add(parent, new TaskChildFinishedV1(task.TaskId, task.Attempt, resultId));
            else
                batch.Archive(await tasks.Memory(task.ThreadId!.Value)
                    ?? throw new InvalidOperationException("The root session is missing."), task.TaskId, phase);
        }
        await batch.Save(handler);
        return task.Delegated;
    }

    private static TaskPhase Outcome(TaskStateData task, TaskTurnReport report)
    {
        if (task.HasPendingWork || report.Pending || task.Delegated)
            return TaskPhase.Waiting;
        if (!string.IsNullOrWhiteSpace(report.Failure))
            return TaskPhase.Failed;
        return report.TurnId.HasValue && !string.IsNullOrWhiteSpace(report.Answer)
            ? TaskPhase.Completed : TaskPhase.Waiting;
    }
}
