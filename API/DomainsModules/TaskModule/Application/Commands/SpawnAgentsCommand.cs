using ActionModule.Shared;
using ActionModule.Shared.Models;
using TaskModule.Application.DTOs;
using TaskModule.Domain;
using TaskModule.Domain.Events;
using TaskModule.Shared;
using EventSourcing.Core;
using EventSourcing.Shared.Models;
using MemoryModule.Domain.Events;
using SharedModule.Constants;

namespace TaskModule.Application.Commands;

/// <summary>
/// Adds one child task per prompt under the caller's task. A coordinator session without a task starts a new assignment.
/// </summary>
public sealed class SpawnAgentsCommand(
    StateMachineHandler handler, TaskReader reader, CallerSessions callers, DelegationTargets targets
) : Command<DelegationResult>
{
    public Guid SessionId { get; set; }
    public List<SpawnAgentTaskDto> Tasks { get; set; } = [];

    public override Task<bool> IsAuthorized(Executor executor) =>
        Task.FromResult(executor is { SandboxSession: not null, IsSandboxSupervisor: false });

    public override Task<bool> CanExecute(Executor executor) =>
        Task.FromResult(SessionId != Guid.Empty && Tasks.Count > 0);

    protected override async Task<DelegationResult> ExecuteInternal(Executor executor)
    {
        var caller = await callers.Resolve(executor, SessionId);
        var allowed = await targets.Of(caller.AgentId);
        var spawned = new List<SpawnedAgentTask>();
        foreach (var spawnRequest in Tasks)
        {
            if (!allowed.TryGetValue(spawnRequest.Agent.Trim(), out var agentId))
                throw new InvalidOperationException($"You cannot delegate to '{spawnRequest.Agent}'.");
            spawned.Add(new SpawnedAgentTask(new TaskId(AggregateId.New().Value), agentId, spawnRequest.Prompt));
        }

        var events = new List<EventPayload>();
        TaskId rootTaskId;
        TaskId parentId;
        if (caller.Task is { } task)
        {
            rootTaskId = new TaskId(caller.TaskStateData!.Id.Value);
            parentId = task.Id;
        }
        else
        {
            rootTaskId = new TaskId(AggregateId.New().Value);
            parentId = rootTaskId;
            events.AddRange(await StartAssignment(executor, caller, rootTaskId));
        }

        events.Add(EventPayload.Create(executor.Id, AggregateId.FromDatabaseGuid(rootTaskId.Value),
            StateMachineIds.Tasks, new AgentTasksSpawnedV1(parentId, [.. spawned])));
        await handler.ExecuteEvents(events);
        return new DelegationResult(spawned.Select(child => child.Id.Value).ToList());
    }

    private async Task<List<EventPayload>> StartAssignment(Executor executor, CallerSession caller, TaskId rootTaskId)
    {
        var sandbox = executor.SandboxSession!;
        var project = await reader.Project(sandbox.ProjectId);
        if (project?.SandboxConfiguration?.CoordinatorAgentId != caller.AgentId)
            throw new UnauthorizedAccessException("Only the project's coordinator can start an assignment.");

        return
        [
            EventPayload.Create(executor.Id, AggregateId.FromDatabaseGuid(rootTaskId.Value), StateMachineIds.Tasks,
                TaskCreatedFactory.ForChat(rootTaskId, sandbox.SandboxId, caller.AgentId, caller.Session.ThreadId.Value)),
            EventPayload.Create(executor.Id, caller.Session.Id, StateMachineIds.Memory,
                new MemoryTaskAssignedV1(caller.Session.ThreadId, sandbox.ProjectId, sandbox.SandboxId, caller.AgentId,
                    rootTaskId, rootTaskId))
        ];
    }
}
