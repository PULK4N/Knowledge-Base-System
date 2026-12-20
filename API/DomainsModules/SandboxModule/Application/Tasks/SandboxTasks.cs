using ActionModule.Shared.Models;
using EventSourcing.Core;
using EventSourcing.Shared.Models;
using IdentityModule.Domain;
using IdentityModule.Shared;
using MemoryModule.Domain;
using MemoryModule.Domain.Models;
using ProjectModule.Shared;
using SandboxModule.Domain;
using SandboxModule.Shared;

namespace SandboxModule.Application.Tasks;

public sealed class SandboxTasks(StateMachineHandler handler, SandboxProjects projects)
{
    public async Task<TaskStateData> Get(TaskId id) =>
        (await handler.GetByAggregateId(AggregateId.FromDatabaseGuid(id.Value)))?.StateData as TaskStateData
            ?? throw new InvalidOperationException("Unknown task.");

    public async Task<TaskStateData> Scoped(TaskId id, SandboxSession session)
    {
        var task = await Get(id);
        if (task.ProjectId != session.ProjectId || task.SandboxId != session.SandboxId)
            throw new UnauthorizedAccessException();
        return task;
    }

    public async Task<AccountStateData?> Agent(UserId id) =>
        (await handler.GetByAggregateId(AggregateId.FromDatabaseGuid(id.Value)))?.StateData
            is AccountStateData { IsCreated: true, IsAgent: true, IsDeleted: false } agent ? agent : null;

    public async Task<MemoryStateData?> Memory(Guid thread)
    {
        var map = (await handler.GetByAggregateId(MemoryAggregateIds.SessionAggregateMap))?.StateData
            as SessionAggregateMapStateData;
        if (map is null || !map.AggregateIdsBySession.TryGetValue(new ThreadId(thread), out var id))
            return null;
        return (await handler.GetByAggregateId(id))?.StateData as MemoryStateData
            ?? throw new InvalidOperationException("The mapped session is unavailable.");
    }

    public async Task<TaskStateData?> Caller(Executor executor, Guid thread)
    {
        var session = executor.SandboxSession ?? throw new UnauthorizedAccessException();
        var user = new UserId(executor.Id.Value);
        var runtime = await projects.Runtime(session.SandboxId);
        if (executor.IsSandboxSupervisor || runtime is null || !runtime.ReadyAgents.Contains(user) ||
            runtime.ThreadOwners.GetValueOrDefault(thread) != user || await Agent(user) is null ||
            !await projects.HasSandbox(session))
            throw new UnauthorizedAccessException("This agent does not own the session.");

        var memory = await Memory(thread);
        if (memory is null)
            return null;
        if (memory.IsDeleted || memory.SandboxId != session.SandboxId || memory.ProjectId != session.ProjectId)
            throw new UnauthorizedAccessException();
        if (memory.TaskId is not { } id)
            return null;
        var task = await Scoped(id, session);
        if (task.ThreadId != thread || task.AgentId != user || task.RootTaskId != memory.RootTaskId)
            throw new UnauthorizedAccessException();
        return task;
    }

    public async Task RequireDescendant(TaskStateData caller, TaskStateData target)
    {
        var cursor = target;
        while (cursor.TaskId != caller.TaskId)
        {
            if (cursor.RootTaskId != caller.RootTaskId || cursor.ParentTaskId is not { } parent)
                throw new UnauthorizedAccessException("Only this task and its descendants are visible.");
            cursor = await Scoped(parent, new SandboxSession(caller.ProjectId, caller.SandboxId));
        }
    }

    public async IAsyncEnumerable<TaskStateData> Branch(TaskStateData first)
    {
        var session = new SandboxSession(first.ProjectId, first.SandboxId);
        var pending = new Stack<TaskId>();
        pending.Push(first.TaskId);
        while (pending.TryPop(out var taskId))
        {
            var node = taskId == first.TaskId ? first : await Scoped(taskId, session);
            yield return node;
            foreach (var child in node.Children.AsEnumerable().Reverse())
                pending.Push(child);
        }
    }
}
