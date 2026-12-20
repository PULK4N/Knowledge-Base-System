using EventSourcing.Core;
using IdentityModule.Shared;
using MemoryModule.Domain;
using MemoryModule.Domain.Models;
using ActionModule.Shared;
using ActionModule.Shared.Models;
using SandboxModule.Application.DTOs;
using SandboxModule.Application.Tasks;
using SandboxModule.Shared;

namespace SandboxModule.Application.Queries;

public sealed class GetTaskTreeQuery(SandboxTasks tasks, StateMachineHandler handler) : Query<TaskTreeDto>
{
    public Guid RootTaskId { get; set; }

    public override Task<bool> IsAuthorized(Executor executor) =>
        Task.FromResult(executor.IsAdministrator);

    public override Task<bool> CanExecute(Executor executor) =>
        Task.FromResult(RootTaskId != Guid.Empty);

    protected override async Task<TaskTreeDto> ExecuteInternal(Executor executor)
    {
        var root = await tasks.Get(new TaskId(RootTaskId));
        if (root.TaskId != root.RootTaskId || root.ParentTaskId.HasValue)
            throw new InvalidOperationException("Choose the root of an assignment.");

        var sessions = (await handler.GetByAggregateId(MemoryAggregateIds.SessionAggregateMap))?.StateData
            as SessionAggregateMapStateData;
        var labels = new Dictionary<UserId, string>();
        var depths = new Dictionary<TaskId, int>();
        var rows = new List<TaskRowDto>();
        await foreach (var task in tasks.Branch(root))
        {
            if (rows.Count == MaximumRows)
                return new TaskTreeDto(rows, true);
            if (task.RootTaskId != root.TaskId)
                throw new InvalidOperationException("Unexpected task in this assignment.");

            if (!labels.TryGetValue(task.AgentId, out var username))
                labels[task.AgentId] = username = (await tasks.Agent(task.AgentId))?.UserName ?? "Deleted agent";
            var depth = task.ParentTaskId is { } parent ? depths[parent] + 1 : 0;
            depths[task.TaskId] = depth;
            Guid? memoryId = task.ThreadId is { } thread && sessions is not null &&
                sessions.AggregateIdsBySession.TryGetValue(new ThreadId(thread), out var memory) ? memory.Value : null;
            rows.Add(new TaskRowDto(task.Id.Value, task.ParentTaskId?.Value, depth, username, task.Phase.ToString(),
                memoryId, task.Notes.Count));
        }
        return new TaskTreeDto(rows, false);
    }

    private const int MaximumRows = 500;
}
