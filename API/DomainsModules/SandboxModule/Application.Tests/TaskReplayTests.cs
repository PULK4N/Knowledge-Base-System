using EventSourcing.Shared.Interfaces;
using EventSourcing.Shared.Models;
using IdentityModule.Shared;
using MemoryModule.Domain;
using MemoryModule.Domain.Events;
using MemoryModule.Domain.Models;
using ProjectModule.Shared;
using SandboxModule.Domain;
using SandboxModule.Domain.Events;
using SandboxModule.Shared;
using SharedModule.Constants;

namespace SandboxModule.Application.Tests;

public sealed class TaskReplayTests
{
    private readonly AggregateId _id = AggregateId.FromDatabaseGuid(Guid.NewGuid());
    private readonly Guid _thread = Guid.NewGuid();
    private readonly Guid _run = Guid.NewGuid();
    private readonly TaskId _root = new(Guid.NewGuid());

    private TaskCreatedV1 Child(SandboxTestWorld world) =>
        new(new ProjectId(world.ProjectId), new SandboxId(world.SandboxId), new UserId(world.Agent.Id.Value),
            _root, _root, null, null, "First");

    private Task Save(SandboxTestWorld world, string machine, IEvent change) =>
        world.Handler.ExecuteEvents(EventPayload.Create(world.Agent.Id, _id, machine, change));

    [Fact]
    public async Task ReopenPreservesThreadNotesAndFailedAttempt()
    {
        var world = await SandboxTestWorld.Create(false);
        foreach (var change in new List<IEvent>
        {
            Child(world), new TaskClaimedV1(1, _run, null), new TaskThreadBoundV1(_run, _thread),
            new TaskNoteAddedV1("Checked API"),
            new TaskTurnEndedV1(_run, null, TaskPhase.Failed, "Interrupted", Guid.NewGuid()),
            new TaskReopenedV1(2, "Retry")
        })
            await Save(world, StateMachineIds.SandboxTask, change);

        var state = Assert.IsType<TaskStateData>((await world.Handler.GetByAggregateId(_id))!.StateData);
        Assert.Equal(_thread, state.ThreadId);
        Assert.Equal(2, state.Attempt);
        Assert.Equal(TaskPhase.Queued, state.Phase);
        Assert.Equal("First", Assert.Single(state.History).Prompt);
        Assert.Equal("Checked API", Assert.Single(state.Notes).Content);
    }

    [Fact]
    public async Task RootCanHaveSuccessiveAssignments()
    {
        var world = await SandboxTestWorld.Create(false);
        var assignment = new MemoryTaskAssignedV1(new ThreadId(_thread), new ProjectId(world.ProjectId),
            new SandboxId(world.SandboxId), _root, _root);
        await Save(world, StateMachineIds.Memory, assignment);
        await Save(world, StateMachineIds.Memory, new MemoryRootTaskArchivedV1(_root, TaskPhase.Completed));
        var next = new TaskId(Guid.NewGuid());
        await Save(world, StateMachineIds.Memory, assignment with { TaskId = next, RootTaskId = next });
        var state = Assert.IsType<MemoryStateData>((await world.Handler.GetByAggregateId(_id))!.StateData);
        Assert.Equal(next, state.TaskId);
        Assert.Equal(next, state.RootTaskId);
        Assert.Equal(_root, Assert.Single(state.ArchivedRootTaskIds));
    }
}
