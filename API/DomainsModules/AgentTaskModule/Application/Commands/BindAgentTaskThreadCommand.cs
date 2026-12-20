using ActionModule.Shared;
using ActionModule.Shared.Models;
using AgentTaskModule.Domain.Events;
using AgentTaskModule.Shared;
using EventSourcing.Core;
using EventSourcing.Shared.Models;
using MemoryModule.Domain.Events;
using MemoryModule.Domain.Models;
using SharedModule.Constants;

namespace AgentTaskModule.Application.Commands;

/// <summary>The supervisor started a new Codex thread for a child task; link both before the prompt is sent.</summary>
public sealed class BindAgentTaskThreadCommand(StateMachineHandler handler, AgentTaskReader reader) : Command<bool>
{
    public Guid RootTaskId { get; set; }
    public Guid TaskId { get; set; }
    public Guid ThreadId { get; set; }

    public override Task<bool> IsAuthorized(Executor executor) =>
        Task.FromResult(executor is { SandboxSession: not null, IsSandboxSupervisor: true });

    public override Task<bool> CanExecute(Executor executor) =>
        Task.FromResult(RootTaskId != Guid.Empty && TaskId != Guid.Empty && ThreadId != Guid.Empty);

    protected override async Task<bool> ExecuteInternal(Executor executor)
    {
        var sandbox = executor.SandboxSession!;
        var assignment = await reader.Assignment(new AgentTaskId(RootTaskId));
        var task = assignment.Find(new AgentTaskId(TaskId));
        if (assignment.SandboxId != sandbox.SandboxId || task is null)
            throw new UnauthorizedAccessException("The task belongs to another sandbox.");

        var thread = new ThreadId(ThreadId);
        var session = await reader.Session(ThreadId);
        var memoryId = session?.Id ?? AggregateId.New();
        var events = new List<EventPayload>
        {
            EventPayload.Create(executor.Id, assignment.Id, StateMachineIds.AgentTask,
                new AgentTaskThreadBoundV1(task.Id, ThreadId)),
            EventPayload.Create(executor.Id, memoryId, StateMachineIds.Memory,
                new MemoryTaskAssignedV1(thread, sandbox.ProjectId, sandbox.SandboxId, task.AgentId, task.Id,
                    assignment.Root.Id))
        };
        if (session is null)
            events.Add(EventPayload.Create(executor.Id, MemoryModule.Domain.MemoryAggregateIds.SessionAggregateMap,
                StateMachineIds.SessionAggregateMap, new SessionAggregateMapAddedV1(thread, memoryId)));
        await handler.ExecuteEvents(events);
        return true;
    }
}
