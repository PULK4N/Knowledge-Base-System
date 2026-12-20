using SandboxModule.Application.Hooks;
using SharedModule.DistributedMessaging.Publishing;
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

    private TaskCompletion Completion => new(_world.Handler, _tasks);
    private ClaimTaskCommand Claim(TaskDispatch dispatch) =>
        new(_world.Handler, _tasks, _world.Projects, new AgentResultFormatter(_tasks)) { Dispatch = dispatch };
    private Task<bool> Bind(TaskDispatch dispatch) =>
        new BindTaskCommand(_world.Handler, _tasks, _world.Projects) { Dispatch = dispatch }.Execute(Supervisor);
    private Task<int> Recover(Guid? agentId) =>
        new RecoverTasksCommand(_world.Projects, _tasks, Completion) { AgentId = agentId }.Execute(Supervisor);
    private Executor Supervisor => new()
        { Id = EventExecutor.FromDatabaseGuid(_world.SandboxId), SandboxSession = Session, IsSandboxSupervisor = true };

    private TaskDispatch Root => new(Coordinator.Id.Value, _thread, null, null, Guid.NewGuid(), null);

    private async Task<TaskDispatch> Start(Guid taskId, Executor owner)
    {
        var dispatch = new TaskDispatch(owner.Id.Value, null, taskId, 1, Guid.NewGuid(), null);
        var command = Claim(dispatch);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => command.Execute(owner));
        Assert.True((await command.Execute(Supervisor)).Accepted);
        Assert.True((await command.Execute(Supervisor)).Accepted);
        dispatch = dispatch with { ThreadId = Guid.NewGuid() };
        Assert.True(await Bind(dispatch));
        Assert.True(await Bind(dispatch));
        Assert.False(await Bind(dispatch with { ThreadId = Guid.NewGuid() }));
        Assert.Equal(taskId, (await _tasks.Caller(owner, dispatch.ThreadId!.Value))!.Id.Value);
        return dispatch;
    }

    private async Task<TaskDispatch> Receive(Guid taskId, Executor owner)
    {
        var task = await _tasks.Get(new TaskId(taskId));
        var request = new TaskDispatch(owner.Id.Value, task.ThreadId, taskId, task.Attempt,
            Guid.NewGuid(), task.Results.First().Key);
        var claim = await Claim(request).Execute(Supervisor);
        Assert.True(claim.Accepted);
        Assert.Contains("agent_result", claim.Input);
        return request;
    }

    private Task<bool> Finish(TaskDispatch dispatch, Guid turn, bool pending) =>
        Completion.Finish(Supervisor, new TaskTurnReport(dispatch, turn, "answer", null, pending));

    [Fact]
    public async Task TwoResultsAreConsumedOnceAndOnlyTheLastAnswerArchivesTheRoot()
    {
        await Setup();
        var result = await Spawn("other", "other").Execute(Coordinator);
        var outbox = new DeliveryOutbox();
        var hook = new SandboxTaskQueueHook(_tasks, outbox);
        foreach (var change in _world.Store.Written.Where(payload => payload.EventData is TaskCreatedV1))
            await hook.Execute(change);
        Assert.Equal(2, outbox.Messages.Count);
        Assert.All(outbox.Messages, message => Assert.Equal(AgentQueue.ForSandbox(_world.SandboxId), message.QueueName));
        var firstChild = await Start(result.Children[0], Developer);
        var secondChild = await Start(result.Children[1], Developer);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => new ReadTaskNotesQuery(_tasks)
            { SessionId = firstChild.ThreadId!.Value, TaskId = secondChild.TaskId!.Value }.Execute(Developer));
        foreach (var child in new[] { firstChild, secondChild })
        {
            var turn = Guid.NewGuid();
            await Finish(child, turn, false);
            await Finish(child, turn, false);
        }
        Assert.Equal(2, _world.Store.EventsOf<TaskChildFinishedV1>().Count);
        foreach (var change in _world.Store.Written.Where(payload => payload.EventData is TaskChildFinishedV1))
            await hook.Execute(change);
        Assert.Equal(4, outbox.Messages.Count);
        Assert.True(await Finish(Root, _turn, false));
        var first = await Receive(result.TaskId, Coordinator);
        await Finish(first, Guid.NewGuid(), false);
        Assert.False((await Claim(first).Execute(Supervisor)).Accepted);
        Assert.NotNull((await _tasks.Memory(_thread))!.TaskId);
        var second = await Receive(result.TaskId, Coordinator);
        await Finish(second, Guid.NewGuid(), true);
        var follow = Root;
        var claim = await Claim(follow).Execute(Supervisor);
        Assert.Equal(result.TaskId, claim.TaskId);
        await Finish(follow with { TaskId = claim.TaskId, Attempt = claim.Attempt }, Guid.NewGuid(), false);
        var memory = await _tasks.Memory(_thread);
        Assert.Null(memory!.TaskId);
        Assert.Equal(result.TaskId, Assert.Single(memory.ArchivedRootTaskIds).Value);
        Assert.Equal(firstChild.TaskId, (await _tasks.Memory(firstChild.ThreadId!.Value))!.TaskId!.Value.Value);
    }

    [Fact]
    public async Task RecoveryFailsOnlyRunningWorkAndReopenKeepsTheOriginalChild()
    {
        await Setup();
        var result = await Spawn("other").Execute(Coordinator);
        var child = await Start(result.Children.Single(), Developer);
        Assert.True(await Finish(Root, _turn, false));
        Assert.Equal(1, await Recover(Developer.Id.Value));
        Assert.Equal(0, await Recover(null));
        var parent = await Receive(result.TaskId, Coordinator);
        var send = new SendAgentCommand(_delegation)
            { SessionId = _thread, TaskId = child.TaskId!.Value, Message = "Retry" };
        await send.Execute(Coordinator);
        await Assert.ThrowsAsync<InvalidOperationException>(() => send.Execute(Coordinator));
        Assert.True(await Finish(parent, Guid.NewGuid(), false));
        var retry = child with { Attempt = 2, ExecutionId = Guid.NewGuid() };
        Assert.Equal(child.ThreadId, (await Claim(retry).Execute(Supervisor)).ThreadId);
        await Finish(child, Guid.NewGuid(), false);
        Assert.Equal(TaskPhase.Running, (await _tasks.Get(new TaskId(send.TaskId))).Phase);
        await Finish(retry, Guid.NewGuid(), false);
        var history = (await _tasks.Get(new TaskId(send.TaskId))).History;
        Assert.Equal(new[] { TaskPhase.Failed, TaskPhase.Completed }, history.Select(item => item.Phase));
    }

    [Fact]
    public async Task GrandchildMustFinishBeforeChildCanReportToCoordinator()
    {
        await Setup();
        var id = AggregateId.New();
        var tester = new Executor { Id = EventExecutor.FromDatabaseGuid(id.Value), SandboxSession = Session };
        await _world.Handler.ExecuteEvents(EventPayload.Create(Coordinator.Id, id, StateMachineIds.Identity,
            new AgentCreatedV1("tester", "Tester", false, [])));
        var dev = new UserId(Developer.Id.Value);
        var test = new UserId(id.Value);
        await _world.Handler.ExecuteEvents(EventPayload.Create(Coordinator.Id, AgentCoordination.Id,
            StateMachineIds.AgentCoordination, new AgentDelegationsSetV1(dev, [test], 1)));
        await SandboxRuntimeTests.Save(_world, new SandboxAgentsReadyV1([new UserId(Coordinator.Id.Value), dev, test]));
        var root = await Spawn("other").Execute(Coordinator);
        var child = await Start(root.Children.Single(), Developer);
        await Finish(Root, _turn, false);
        var spawn = Spawn("tester");
        spawn.SessionId = child.ThreadId!.Value;
        var nested = await spawn.Execute(Developer);
        await Finish(child, Guid.NewGuid(), false);
        Assert.Empty((await _tasks.Get(new TaskId(root.TaskId))).Results);
        var leaf = await Start(nested.Children.Single(), tester);
        await Finish(leaf, Guid.NewGuid(), false);
        Assert.Empty((await _tasks.Get(new TaskId(root.TaskId))).Results);
        await Finish(await Receive(nested.TaskId, Developer), Guid.NewGuid(), false);
        await Finish(await Receive(root.TaskId, Coordinator), Guid.NewGuid(), false);
        Assert.Single((await _tasks.Memory(_thread))!.ArchivedRootTaskIds);
    }

    [Fact]
    public async Task AssignmentAlsoAttachesToAnExistingHookSession()
    {
        await Setup();
        var root = await Spawn("other").Execute(Coordinator);
        var thread = new MemoryModule.Domain.Models.ThreadId(Guid.NewGuid());
        var memory = AggregateId.New();
        await _world.Handler.ExecuteEvents([
            EventPayload.Create(Developer.Id, MemoryModule.Domain.MemoryAggregateIds.SessionAggregateMap,
                StateMachineIds.SessionAggregateMap,
                new MemoryModule.Domain.Events.SessionAggregateMapAddedV1(thread, memory)),
            EventPayload.Create(Developer.Id, memory, StateMachineIds.Memory,
                new MemoryModule.Domain.Events.CodexPromptHookRecordedV1(thread,
                    new MemoryModule.Domain.Models.PromptId(Guid.NewGuid()), "UserPromptSubmit",
                    System.Text.Json.JsonSerializer.SerializeToElement(new { prompt = "Hello" })))]);
        var dispatch = new TaskDispatch(Developer.Id.Value, null, root.Children.Single(), 1, Guid.NewGuid(), null);
        Assert.True((await Claim(dispatch).Execute(Supervisor)).Accepted);
        Assert.True(await Bind(dispatch with { ThreadId = thread.Value }));
        var mapped = await _tasks.Memory(thread.Value);
        Assert.Equal(memory, mapped!.Id);
        Assert.Single(mapped.ChatPrompts);
        Assert.Equal(root.TaskId, mapped.RootTaskId!.Value.Value);
    }
}
