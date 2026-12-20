using ActionModule.Shared.Models;
using EventSourcing.Core;
using EventSourcing.Shared.Interfaces;
using EventSourcing.Shared.Models;
using MemoryModule.Domain;
using MemoryModule.Domain.Events;
using MemoryModule.Domain.Models;
using SandboxModule.Domain.Events;
using SandboxModule.Shared;
using SharedModule.Constants;

namespace SandboxModule.Application.Tasks;

/// <summary>Commit the task, related streams and session mapping together.</summary>
internal sealed class TaskBatch(Executor executor)
{
    private readonly List<EventPayload> _events = [];

    public void Add(TaskId task, IEvent change) =>
        _events.Add(EventPayload.Create(executor.Id, AggregateId.FromDatabaseGuid(task.Value),
            StateMachineIds.SandboxTask, change));

    public void Runtime(IEvent change) =>
        _events.Add(EventPayload.Create(executor.Id, AggregateId.FromDatabaseGuid(executor.SandboxSession!.SandboxId.Value),
            StateMachineIds.SandboxRuntime, change));

    public void Archive(MemoryStateData memory, TaskId task, TaskPhase phase) =>
        _events.Add(EventPayload.Create(executor.Id, memory.Id, StateMachineIds.Memory,
            new MemoryRootTaskArchivedV1(task, phase)));

    public void Assign(MemoryStateData? memory, Guid thread, TaskId task, TaskId root)
    {
        var session = executor.SandboxSession!;
        var id = memory?.Id ?? AggregateId.New();
        var threadId = new ThreadId(thread);
        if (memory is null)
            _events.Add(EventPayload.Create(executor.Id, MemoryModule.Domain.MemoryAggregateIds.SessionAggregateMap,
                StateMachineIds.SessionAggregateMap, new SessionAggregateMapAddedV1(threadId, id)));
        _events.Add(EventPayload.Create(executor.Id, id, StateMachineIds.Memory,
            new MemoryTaskAssignedV1(threadId, session.ProjectId, session.SandboxId, task, root)));
    }

    public Task Save(StateMachineHandler handler) => handler.ExecuteEvents(_events);
}
