using ActionModule.Shared;
using ActionModule.Shared.Models;
using TaskModule.Domain.Events;
using TaskModule.Shared;
using EventSourcing.Core;
using EventSourcing.Shared.Models;
using MemoryModule.Domain.Events;
using MemoryModule.Domain.Models;
using SharedModule.Constants;

namespace TaskModule.Application.Commands;

/// <summary>Link a delegated or predefined agent to its thread before the supervisor sends the prompt.</summary>
public sealed class BindAgentTaskThreadCommand(StateMachineHandler handler, TaskReader reader) : Command<bool>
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
        var rootId = new TaskId(RootTaskId);
        var taskStateData = await reader.GetTaskStateData(rootId);
        var task = taskStateData.Agents.GetValueOrDefault(new TaskId(TaskId));
        if (task is null || task.SandboxId != sandbox.SandboxId)
            throw new UnauthorizedAccessException("The task belongs to another sandbox.");

        var thread = new ThreadId(ThreadId);
        var session = await reader.Session(ThreadId);
        if (taskStateData.CurrentStepNumber > 0 && task.CurrentAttempt.ThreadId == ThreadId &&
            session?.RootTaskId == rootId && session.TaskId == task.Id)
            return true;
        var memoryId = session?.Id ?? AggregateId.New();
        var events = new List<EventPayload>
        {
            EventPayload.Create(executor.Id, taskStateData.Id, StateMachineIds.Tasks,
                new AgentTaskThreadBoundV1(task.Id, ThreadId)),
            EventPayload.Create(executor.Id, memoryId, StateMachineIds.Memory,
                new MemoryTaskAssignedV1(thread, sandbox.ProjectId, sandbox.SandboxId, task.AgentId, task.Id, rootId))
        };
        if (session is null)
            events.Add(EventPayload.Create(executor.Id, MemoryModule.Domain.MemoryAggregateIds.SessionAggregateMap,
                StateMachineIds.SessionAggregateMap, new SessionAggregateMapAddedV1(thread, memoryId)));
        await handler.ExecuteEvents(events);
        return true;
    }
}
