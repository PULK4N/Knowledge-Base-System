using ActionModule.Shared;
using ActionModule.Shared.Models;
using SandboxModule.Application.DTOs;
using SandboxModule.Application.Tasks;

namespace SandboxModule.Application.Commands;

public sealed class RecoverTasksCommand(SandboxProjects projects, SandboxTasks tasks, TaskCompletion completion) : Command<int>
{
    public Guid? AgentId { get; set; }

    public override Task<bool> IsAuthorized(Executor executor) =>
        Task.FromResult(executor is { SandboxSession: not null, IsSandboxSupervisor: true });

    protected override async Task<int> ExecuteInternal(Executor executor)
    {
        var session = executor.SandboxSession!;
        var runtime = await projects.Runtime(session.SandboxId);
        var count = 0;
        foreach (var (taskId, executionId) in runtime?.Executions ?? [])
        {
            var task = await tasks.Scoped(taskId, session);
            if ((AgentId.HasValue && AgentId != task.AgentId.Value) || task.ExecutionId != executionId)
                continue;
            var dispatch = new TaskDispatch(task.AgentId.Value, task.ThreadId, taskId.Value, task.Attempt,
                executionId, task.ProcessingResultId);
            await completion.Finish(executor, new TaskTurnReport(dispatch, null, null, "Codex execution was interrupted.", false));
            count++;
        }
        return count;
    }
}
