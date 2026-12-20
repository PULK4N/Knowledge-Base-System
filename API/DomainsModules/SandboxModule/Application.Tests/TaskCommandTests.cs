using ActionModule.Shared.Models;
using EventSourcing.Shared.Models;
using IdentityModule.Application;
using IdentityModule.Domain.Events;
using IdentityModule.Shared;
using ProjectModule.Shared;
using SandboxModule.Application.Commands;
using SandboxModule.Application.DTOs;
using SandboxModule.Application.Queries;
using SandboxModule.Application.Tasks;
using SandboxModule.Domain.Events;
using SandboxModule.Shared;
using SharedModule.Constants;

namespace SandboxModule.Application.Tests;

public sealed class TaskCommandTests
{
    private SandboxTestWorld _world = null!;
    private SandboxTasks _tasks = null!;
    private TaskDelegation _delegation = null!;
    private readonly Guid _thread = Guid.NewGuid();
    private readonly Guid _turn = Guid.NewGuid();
    private SandboxSession Session => new(new ProjectId(_world.ProjectId), new SandboxId(_world.SandboxId));
    private Executor Coordinator => new() { Id = _world.Agent.Id, SandboxSession = Session };
    private Executor Developer => new() { Id = _world.OtherAgent.Id, SandboxSession = Session };

    private async Task Setup()
    {
        _world = await SandboxTestWorld.Create(false);
        _tasks = new SandboxTasks(_world.Handler, _world.Projects);
        _delegation = new TaskDelegation(_world.Handler, _tasks, _world.Projects);
        var first = new UserId(Coordinator.Id.Value);
        var second = new UserId(Developer.Id.Value);
        await _world.Handler.ExecuteEvents(EventPayload.Create(Coordinator.Id, AgentCoordination.Id,
            StateMachineIds.AgentCoordination, new AgentDelegationsSetV1(first, [second], 0)));
        await SandboxRuntimeTests.Save(_world, new SandboxProvisionedV1());
        await SandboxRuntimeTests.Save(_world, new SandboxAgentsReadyV1([first, second]));
        await SandboxRuntimeTests.Save(_world, new SandboxThreadAssignedV1(_thread, first));
    }

    private SpawnAgentsCommand Spawn(params string[] names) => new(_delegation)
    {
        SessionId = _thread, TurnId = _turn,
        Tasks = names.Select(name => new SpawnTaskDto(name, "Do work")).ToList()
    };

    [Fact]
    public async Task RejectedBatchMakesNoAssignmentOrPartialDispatch()
    {
        await Setup();
        var before = _world.Store.Written.Count;
        await Assert.ThrowsAsync<InvalidOperationException>(() => Spawn("other", "missing").Execute(Coordinator));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => Spawn("other").Execute(Developer));
        Assert.Equal(before, _world.Store.Written.Count);
        Assert.Null(await _tasks.Memory(_thread));
    }

    [Fact]
    public async Task FirstDelegationCreatesOneRootAndDistinctChildrenAndScopesNotes()
    {
        await Setup();
        var result = await Spawn("other", "other").Execute(Coordinator);
        var parent = await _tasks.Caller(Coordinator, _thread);
        Assert.True(result.Interrupt);
        Assert.Equal(result.TaskId, parent!.RootTaskId.Value);
        Assert.Equal(2, parent.Outstanding.Count);
        Assert.Equal(2, result.Children.Distinct().Count());
        foreach (var id in result.Children)
        {
            var child = await _tasks.Get(new TaskId(id));
            Assert.Equal(parent.TaskId, child.ParentTaskId);
            Assert.Equal(Developer.Id.Value, child.AgentId.Value);
            Assert.Null(child.ThreadId);
        }

        await new AddTaskNoteCommand(_world.Handler, _tasks) { SessionId = _thread, Content = "Call API" }
            .Execute(Coordinator);
        var notes = await new ReadTaskNotesQuery(_tasks)
            { SessionId = _thread, TaskId = result.TaskId, IncludeDescendants = true }.Execute(Coordinator);
        Assert.Equal(3, notes.Count);
        Assert.Equal("Call API", Assert.Single(notes[0].Notes).Content);
        await Assert.ThrowsAsync<InvalidOperationException>(() => Spawn("other").Execute(Coordinator));
    }
}
