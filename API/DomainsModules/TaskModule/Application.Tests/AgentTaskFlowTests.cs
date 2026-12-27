using ProjectModule.Shared;
using TaskModule.Application.Commands;
using TaskModule.Application.DTOs;
using TaskModule.Application.Queries;
using TaskModule.Domain;
using TaskModule.Domain.Events;
using TaskModule.Shared;
using EventSourcing.Shared.Exceptions;

namespace TaskModule.Application.Tests;

public sealed class AgentTaskFlowTests
{
    [Fact]
    public async Task Coordinator_spawn_starts_an_assignment_and_queues_the_child_task_and_a_compact()
    {
        var world = await AgentTaskTestWorld.Create();

        var childId = await Spawn(world, "Build the API");
        await world.RunHooks();

        var session = await world.Session(world.LeadThread);
        var taskStateData = await world.GetTaskStateData(session.RootTaskId!.Value.Value);
        Assert.Equal(session.RootTaskId, session.TaskId);
        Assert.Equal(childId, Assert.Single(taskStateData.Agents[session.RootTaskId.Value].Children).Value);
        Assert.Collection(world.Sent,
            task => Assert.Equal((AgentQueueMessage.TaskKind, (Guid?)null, world.Worker.Id.Value, (Guid?)childId),
                (task.Kind, task.ThreadId, task.AgentId!.Value, task.TaskId)),
            compact => Assert.Equal((AgentQueueMessage.CompactKind, (Guid?)world.LeadThread),
                (compact.Kind, compact.ThreadId)));
    }

    [Fact]
    public async Task Finished_child_reports_to_its_parent_and_the_parent_then_finishes_the_assignment()
    {
        var world = await AgentTaskTestWorld.Create();
        var childId = await Spawn(world, "Build the API");
        var childThread = await Bind(world, childId);

        await world.Hook(world.LeadThread, "Waiting for the worker.", assistant: true);
        await world.Hook(childThread, "API is built.", assistant: true);
        await world.RunHooks();

        var result = world.Sent.Last();
        Assert.Equal((AgentQueueMessage.MessageKind, (Guid?)world.LeadThread), (result.Kind, result.ThreadId));
        Assert.Equal(childId, AgentResultMessage.ChildOf(result.Text!)!.Value.Value);
        var rootTaskId = (await world.Session(world.LeadThread)).RootTaskId!.Value.Value;
        Assert.Equal(TaskRunStatus.Running, (await world.GetTaskStateData(rootTaskId)).Status);

        await world.Hook(world.LeadThread, result.Text!, assistant: false);
        await world.Hook(world.LeadThread, "All done.", assistant: true);
        await world.RunHooks();

        var taskStateData = await world.GetTaskStateData(rootTaskId);
        var root = taskStateData.Agents[new TaskId(rootTaskId)].CurrentAttempt;
        Assert.Equal(TaskRunStatus.Completed, taskStateData.Status);
        Assert.Equal((true, "All done."), (root.IsCompleted, root.Response));
        Assert.Null((await world.Session(world.LeadThread)).TaskId);
    }

    [Fact]
    public async Task Separate_spawns_share_one_step_and_the_coordinator_waits_for_both_results()
    {
        var world = await AgentTaskTestWorld.Create();
        var first = await Spawn(world, "Review policies");
        var second = await Spawn(world, "Review skills");
        await world.RunHooks();

        var root = (await world.Session(world.LeadThread)).RootTaskId!.Value;
        var taskStateData = await world.GetTaskStateData(root.Value);
        Assert.Collection(world.Store.Written.Where(payload => payload.EventExecutionInfo.AggregateId == taskStateData.Id),
            payload =>
            {
                var created = Assert.IsType<TaskCreatedV1>(payload.EventData);
                var stepDefinition = Assert.Single(created.Steps);
                Assert.Empty(stepDefinition.Scripts);
                var coordinator = Assert.Single(stepDefinition.Agents);
                Assert.Equal(root, coordinator.Id);
                Assert.Equal(world.LeadId, coordinator.AgentId.Value);
                Assert.Equal(world.SandboxId, coordinator.SandboxId);
                Assert.Equal(world.LeadThread, coordinator.ThreadId);
                Assert.Null(coordinator.Prompt);
            },
            payload => Assert.IsType<AgentTasksSpawnedV1>(payload.EventData),
            payload => Assert.IsType<AgentTasksSpawnedV1>(payload.EventData));
        Assert.Equal(root, Assert.Single(Assert.Single(taskStateData.Steps).AgentIds));
        Assert.Equal([first, second], taskStateData.Agents[root].Children.Select(id => id.Value));
        Assert.Equal([first, second], world.Sent.Where(message => message.Kind == AgentQueueMessage.TaskKind)
            .Select(message => message.TaskId!.Value));

        var firstThread = await Bind(world, first);
        var secondThread = await Bind(world, second);
        await world.Hook(secondThread, "Skills done.", assistant: true);
        await world.Hook(firstThread, "Policies done.", assistant: true);
        await world.RunHooks();
        var replies = world.Sent.Where(message => message.Kind == AgentQueueMessage.MessageKind).ToList();
        Assert.Equal([second, first], replies.Select(message => AgentResultMessage.ChildOf(message.Text!)!.Value.Value));

        await world.Hook(world.LeadThread, replies[0].Text!, assistant: false);
        await world.Hook(world.LeadThread, "Waiting.", assistant: true);
        await world.RunHooks();
        Assert.Equal(TaskRunStatus.Running, (await world.GetTaskStateData(root.Value)).Status);

        await world.Hook(world.LeadThread, replies[1].Text!, assistant: false);
        await world.Hook(world.LeadThread, "Both done.", assistant: true);
        await world.RunHooks();
        Assert.Equal(TaskRunStatus.Completed, (await world.GetTaskStateData(root.Value)).Status);
        Assert.Null((await world.Session(world.LeadThread)).RootTaskId);
    }

    [Fact]
    public async Task Sessions_page_reads_the_tree_with_session_links_but_a_sandbox_key_cannot()
    {
        var world = await AgentTaskTestWorld.Create();
        var started = await Spawn(world, "Build the API");
        var waiting = await Spawn(world, "Write the docs");
        var childThread = await Bind(world, started);
        await world.Hook(childThread, "API is built.", assistant: true);
        await world.RunHooks();
        var rootTaskId = (await world.Session(world.LeadThread)).RootTaskId!.Value.Value;
        var query = new GetTaskTreeQuery(world.Reader) { RootTaskId = rootTaskId };

        var tree = await query.Execute(AgentTaskTestWorld.Administrator);

        Assert.Equal(((await world.Session(world.LeadThread)).Id.Value, "lead", false),
            (tree.MemoryId!.Value, tree.Agent, tree.IsCompleted));
        var children = tree.Children.ToDictionary(child => child.TaskId);
        Assert.Equal(((await world.Session(childThread)).Id.Value, "worker", true, "API is built."),
            (children[started].MemoryId!.Value, children[started].Agent, children[started].IsCompleted,
                children[started].Response));
        Assert.Equal(((Guid?)null, false), (children[waiting].MemoryId, children[waiting].IsCompleted));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => query.Execute(world.Lead));
    }

    [Fact]
    public async Task Follow_up_reopens_a_finished_child_in_its_own_thread()
    {
        var world = await AgentTaskTestWorld.Create();
        var childId = await Spawn(world, "Build the API");
        var childThread = await Bind(world, childId);
        await world.Hook(childThread, "API is built.", assistant: true);
        await world.RunHooks();
        world.Sent.Clear();

        await new SendAgentCommand(world.Handler, world.Callers, world.Targets)
        {
            SessionId = world.LeadThread, TaskId = childId, Message = "Add tests too."
        }.Execute(world.Lead);
        await world.RunHooks();

        var task = world.Sent.First();
        Assert.Equal((AgentQueueMessage.TaskKind, (Guid?)childThread), (task.Kind, task.ThreadId));
        var rootTaskId = (await world.Session(world.LeadThread)).RootTaskId!.Value.Value;
        Assert.False((await world.GetTaskStateData(rootTaskId)).Agents[new TaskId(childId)].CurrentAttempt.IsCompleted);
    }

    [Fact]
    public async Task Parent_reads_a_child_note_but_the_child_cannot_read_its_parent()
    {
        var world = await AgentTaskTestWorld.Create();
        var childId = await Spawn(world, "Build the API");
        var childThread = await Bind(world, childId);
        await new AddAgentTaskNoteCommand(world.Handler, world.Callers) { SessionId = childThread, Content = "Found a bug." }
            .Execute(world.Worker);
        var rootTaskId = (await world.Session(world.LeadThread)).RootTaskId!.Value.Value;

        var notes = await new ReadAgentTaskNotesQuery(world.Callers)
        {
            SessionId = world.LeadThread, TaskId = rootTaskId, IncludeDescendants = true
        }.Execute(world.Lead);

        Assert.Equal("Found a bug.", notes.Single(task => task.TaskId == childId).Notes.Single().Content);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => new ReadAgentTaskNotesQuery(world.Callers)
        {
            SessionId = childThread, TaskId = rootTaskId
        }.Execute(world.Worker));
    }

    [Theory]
    [InlineData("lead")]
    [InlineData("stranger")]
    public async Task Delegation_outside_the_hierarchy_is_refused(string agent)
    {
        var world = await AgentTaskTestWorld.Create();

        await Assert.ThrowsAsync<InvalidOperationException>(() => Spawn(world, "Build it", agent));

        Assert.Null((await world.Session(world.LeadThread)).RootTaskId);
    }

    [Fact]
    public async Task Invalid_first_spawn_writes_neither_creation_nor_session_link()
    {
        var world = await AgentTaskTestWorld.Create();
        var before = world.Store.Written.Count;

        await Assert.ThrowsAsync<EventValidationException>(() => Spawn(world, " "));

        Assert.Equal(before, world.Store.Written.Count);
        Assert.Null((await world.Session(world.LeadThread)).RootTaskId);
    }

    [Fact]
    public async Task Supervisor_cannot_create_a_chat_assignment()
    {
        var world = await AgentTaskTestWorld.Create();
        var before = world.Store.Written.Count;
        var command = new SpawnAgentsCommand(world.Handler, world.Reader, world.Callers, world.Targets)
        {
            SessionId = world.LeadThread, Tasks = [new SpawnAgentTaskDto("worker", "Build.")]
        };

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => command.Execute(world.Supervisor));

        Assert.Equal(before, world.Store.Written.Count);
    }

    private static async Task<Guid> Spawn(AgentTaskTestWorld world, string prompt, string agent = "worker")
    {
        var result = await new SpawnAgentsCommand(world.Handler, world.Reader, world.Callers, world.Targets)
        {
            SessionId = world.LeadThread, Tasks = [new SpawnAgentTaskDto(agent, prompt)]
        }.Execute(world.Lead);
        return result.TaskIds.Single();
    }

    private static async Task<Guid> Bind(AgentTaskTestWorld world, Guid childId)
    {
        var thread = Guid.NewGuid();
        await new BindAgentTaskThreadCommand(world.Handler, world.Reader)
        {
            RootTaskId = (await world.Session(world.LeadThread)).RootTaskId!.Value.Value, TaskId = childId, ThreadId = thread
        }.Execute(world.Supervisor);
        return thread;
    }
}
