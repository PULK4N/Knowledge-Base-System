using ActionModule.Shared.Models;
using EventSourcing.Core;
using EventSourcing.Shared.Models;
using IdentityModule.Application;
using IdentityModule.Shared;
using SandboxModule.Application.DTOs;
using SandboxModule.Domain;
using SandboxModule.Domain.Events;
using SandboxModule.Shared;

namespace SandboxModule.Application.Tasks;

public sealed class TaskDelegation(StateMachineHandler handler, SandboxTasks tasks, SandboxProjects projects)
{
    private async Task<Dictionary<UserId, string>> Targets(Executor executor)
    {
        var session = executor.SandboxSession!;
        var caller = new UserId(executor.Id.Value);
        var graph = await AgentCoordination.Read(handler);
        var runtime = await projects.Runtime(session.SandboxId);
        var targets = new Dictionary<UserId, string>();
        if (runtime is null || !(await projects.Members(session)).Contains(caller) ||
            !graph.AllowedDelegations.TryGetValue(caller, out var children))
            return targets;
        foreach (var id in children)
            if (runtime.ReadyAgents.Contains(id) && await tasks.Agent(id) is { } account)
                targets.Add(id, account.UserName);
        return targets;
    }

    private async Task RequireRunning(TaskStateData parent)
    {
        if (parent.ExecutionId is null || parent.Delegated || (await tasks.Get(parent.RootTaskId)).Terminal)
            throw new InvalidOperationException("Delegation requires a running task in an active assignment.");
    }

    public async Task<DelegationResult> Spawn(Executor executor, Guid thread, Guid turn, List<SpawnTaskDto> requests)
    {
        var session = executor.SandboxSession!;
        var caller = new UserId(executor.Id.Value);
        var parent = await tasks.Caller(executor, thread);
        if (parent is null)
        {
            var project = await projects.Get(session.ProjectId.Value);
            if (project?.SandboxConfiguration?.CoordinatorAgentId != caller || turn == Guid.Empty)
                throw new UnauthorizedAccessException("Only the coordinator can start a root assignment.");
        }
        else
            await RequireRunning(parent);

        var targets = await Targets(executor);
        var batch = new TaskBatch(executor);
        var id = parent?.TaskId ?? new TaskId(AggregateId.New().Value);
        var root = parent?.RootTaskId ?? id;
        if (parent is null)
        {
            batch.Add(id, new TaskCreatedV1(session.ProjectId, session.SandboxId, caller, id, null, thread, turn, ""));
            batch.Runtime(new SandboxExecutionChangedV1(id, turn));
            batch.Assign(await tasks.Memory(thread), thread, id, id);
        }
        var children = new List<TaskId>();
        foreach (var request in requests)
        {
            var agent = targets.SingleOrDefault(pair =>
                string.Equals(pair.Value, request.Agent?.Trim(), StringComparison.OrdinalIgnoreCase)).Key;
            if (agent == default || string.IsNullOrWhiteSpace(request.Prompt))
                throw new InvalidOperationException("Each task requires a ready, directly allowed agent and a prompt.");
            var child = new TaskId(AggregateId.New().Value);
            children.Add(child);
            batch.Add(child, new TaskCreatedV1(session.ProjectId, session.SandboxId, agent,
                root, id, null, null, request.Prompt));
        }
        batch.Add(id, new TaskDelegatedV1(parent?.ExecutionId ?? turn, [.. children], 1));
        await batch.Save(handler);
        return new DelegationResult(id.Value, children.Select(child => child.Value).ToList());
    }

    public async Task<DelegationResult> Send(Executor executor, Guid thread, TaskId id, string message)
    {
        var parent = await tasks.Caller(executor, thread) ?? throw new UnauthorizedAccessException();
        await RequireRunning(parent);
        var child = await tasks.Scoped(id, executor.SandboxSession!);
        if (child.ParentTaskId != parent.TaskId || !(await Targets(executor)).ContainsKey(child.AgentId))
            throw new UnauthorizedAccessException("Only the direct parent can reopen an allowed child.");
        if (!child.Terminal)
            throw new InvalidOperationException("The child is still busy.");
        if (child.ThreadId is not { } original || (await tasks.Memory(original))?.TaskId != id)
            throw new InvalidOperationException("The child session cannot resume. Spawn a replacement.");
        var batch = new TaskBatch(executor);
        batch.Add(id, new TaskReopenedV1(child.Attempt + 1, message));
        batch.Add(parent.TaskId, new TaskDelegatedV1(parent.ExecutionId!.Value, [id], child.Attempt + 1));
        await batch.Save(handler);
        return new DelegationResult(parent.Id.Value, [id.Value]);
    }
}
