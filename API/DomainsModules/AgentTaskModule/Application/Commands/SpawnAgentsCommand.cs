using ActionModule.Shared;
using ActionModule.Shared.Models;
using AgentTaskModule.Application.DTOs;
using AgentTaskModule.Domain;
using AgentTaskModule.Domain.Events;
using AgentTaskModule.Shared;
using EventSourcing.Core;
using EventSourcing.Shared.Models;
using MemoryModule.Domain.Events;
using SharedModule.Constants;

namespace AgentTaskModule.Application.Commands;

/// <summary>
/// Adds one child task per prompt under the caller's task. A coordinator session without a task starts a new assignment.
/// </summary>
public sealed class SpawnAgentsCommand(
    StateMachineHandler handler, AgentTaskReader reader, CallerSessions callers, DelegationTargets targets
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
        foreach (var request in Tasks)
        {
            if (!allowed.TryGetValue(request.Agent.Trim(), out var agentId))
                throw new InvalidOperationException($"You cannot delegate to '{request.Agent}'.");
            spawned.Add(new SpawnedAgentTask(new AgentTaskId(AggregateId.New().Value), agentId, request.Prompt));
        }

        var events = new List<EventPayload>();
        AgentTaskId rootTaskId;
        AgentTaskId parentId;
        if (caller.Task is { } task)
        {
            rootTaskId = caller.Assignment!.Root.Id;
            parentId = task.Id;
        }
        else
        {
            rootTaskId = new AgentTaskId(AggregateId.New().Value);
            parentId = rootTaskId;
            events.AddRange(await StartAssignment(executor, caller, rootTaskId));
        }

        events.Add(EventPayload.Create(executor.Id, AggregateId.FromDatabaseGuid(rootTaskId.Value),
            StateMachineIds.AgentTask, new AgentTasksSpawnedV1(parentId, [.. spawned])));
        await handler.ExecuteEvents(events);
        return new DelegationResult(spawned.Select(child => child.Id.Value).ToList());
    }

    private async Task<List<EventPayload>> StartAssignment(Executor executor, CallerSession caller, AgentTaskId rootTaskId)
    {
        var sandbox = executor.SandboxSession!;
        var project = await reader.Project(sandbox.ProjectId);
        if (project?.SandboxConfiguration?.CoordinatorAgentId != caller.AgentId)
            throw new UnauthorizedAccessException("Only the project's coordinator can start an assignment.");

        return
        [
            EventPayload.Create(executor.Id, AggregateId.FromDatabaseGuid(rootTaskId.Value), StateMachineIds.AgentTask,
                new AgentTaskCreatedV1(sandbox.SandboxId, caller.AgentId, caller.Session.ThreadId.Value)),
            EventPayload.Create(executor.Id, caller.Session.Id, StateMachineIds.Memory,
                new MemoryTaskAssignedV1(caller.Session.ThreadId, sandbox.ProjectId, sandbox.SandboxId, caller.AgentId,
                    rootTaskId, rootTaskId))
        ];
    }
}
