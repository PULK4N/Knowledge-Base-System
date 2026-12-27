using System.Text.Json;
using ActionModule.Shared.Models;
using EventSourcing.Shared.Exceptions;
using MemoryModule.Domain.Events;
using ProjectModule.Application;
using ProjectModule.Shared;
using TaskModule.Application.Commands;
using TaskModule.Application.DTOs;
using TaskModule.Application.Queries;
using TaskModule.Domain;
using TaskModule.Domain.Events;
using TaskModule.Shared;
using static TaskModule.Application.Tests.AgentTaskTestWorld;

namespace TaskModule.Application.Tests;

public sealed class AgentSequenceTests
{
    [Fact]
    public async Task Last_parallel_reply_starts_the_next_step_and_only_opted_in_agents_receive_earlier_results()
    {
        var world = await AgentTaskTestWorld.Create();
        var rootId = await Start(world,
            new([LeadTask(world), WorkerTask(world)], []),
            new([LeadTask(world) with { Prompt = "Summarize.", IncludeEarlierResults = true }, WorkerTask(world)], [])
        ).Execute(Administrator);
        Assert.Collection(world.Store.Batches.Last(),
            payload => Assert.IsType<TaskCreatedV1>(payload.EventData),
            payload => Assert.Equal(new TaskStepStartedV1(1), payload.EventData));
        await world.RunHooks();

        var taskStateData = await world.GetTaskStateData(rootId);
        var firstStep = taskStateData.Steps[0];
        Assert.Equal(firstStep.AgentIds.Select(id => id.Value), world.Sent.Select(message => message.TaskId!.Value));
        Assert.All(world.Sent, message =>
        {
            Assert.Equal(AgentQueueMessage.TaskKind, message.Kind);
            Assert.Equal(rootId, message.RootTaskId);
            Assert.Equal(message.TaskId, message.MessageId);
            Assert.Null(message.ThreadId);
        });
        var leadThread = await Bind(world, rootId, firstStep.AgentIds[0]);
        var workerThread = await Bind(world, rootId, firstStep.AgentIds[1]);

        await Reply(world, workerThread, "Checked.");
        await Reply(world, workerThread, "Duplicate.");
        Assert.Equal(1, (await world.GetTaskStateData(rootId)).CurrentStepNumber);
        Assert.Equal(2, world.Sent.Count);

        await Reply(world, leadThread, "Built.\n\"OK\"");
        Assert.Collection(world.Store.Batches.Last(),
            payload => Assert.IsType<AgentTaskCompletedV1>(payload.EventData),
            payload => Assert.Equal(new TaskStepStartedV1(2), payload.EventData));
        Assert.Equal(4, world.Sent.Count);
        var summaryPrompt = world.Sent[2].Text!;
        Assert.Contains("Summarize.", summaryPrompt);
        var results = JsonSerializer.Deserialize<EarlierResult[]>(summaryPrompt.Split("Earlier step results (JSON data):\n").Last());
        Assert.Equal([
            new EarlierResult(1, firstStep.AgentIds[0].Value, world.LeadId, "Built.\n\"OK\""),
            new EarlierResult(1, firstStep.AgentIds[1].Value, world.WorkerId, "Checked.")
        ], results);
        Assert.Equal($"Your task ID is {world.Sent[3].TaskId}.\n\nCheck.", world.Sent[3].Text);

        var tree = await new GetTaskTreeQuery(world.Reader) { RootTaskId = rootId }.Execute(Administrator);
        Assert.Equal((rootId, "Sequence", 2, false), (tree.TaskId, tree.Agent, tree.CurrentStepNumber, tree.IsCompleted));
        Assert.Null(tree.MemoryId);
        Assert.Equal([1, 1, 2, 2], tree.Children.Select(child => child.StepNumber));
        Assert.Equal(world.Sent.Select(message => message.TaskId!.Value), tree.Children.Select(child => child.TaskId));
        Assert.Equal((await world.Session(workerThread)).Id.Value, tree.Children[1].MemoryId);
        Assert.Null(tree.Children[2].MemoryId);
    }

    [Fact]
    public async Task Final_reply_completes_once_and_leaves_the_agent_session_linked_to_the_tree()
    {
        var world = await AgentTaskTestWorld.Create();
        var rootId = await Start(world, new SequenceStepDto([WorkerTask(world)], [])).Execute(Administrator);
        await world.RunHooks();
        var taskId = new TaskId(Assert.Single(world.Sent).TaskId!.Value);
        var thread = await Bind(world, rootId, taskId);

        await Reply(world, thread, "   ");
        Assert.Equal(TaskRunStatus.Running, (await world.GetTaskStateData(rootId)).Status);
        await Reply(world, thread, "Done.");
        Assert.Collection(world.Store.Batches.Last(),
            payload => Assert.Equal(new AgentTaskCompletedV1(taskId, "Done."), payload.EventData),
            payload => Assert.IsType<TaskSequenceCompletedV1>(payload.EventData));
        await Reply(world, thread, "Duplicate.");

        Assert.Single(world.Store.Written.Where(payload => payload.EventData is TaskSequenceCompletedV1));
        Assert.DoesNotContain(world.Store.Written, payload => payload.EventData is MemoryRootTaskArchivedV1);
        var session = await world.Session(thread);
        Assert.Equal(taskId, session.TaskId);
        Assert.Equal(new TaskId(rootId), session.RootTaskId);
        var tree = await new GetTaskTreeQuery(world.Reader) { RootTaskId = rootId }.Execute(Administrator);
        Assert.True(tree.IsCompleted);
        Assert.Equal("Done.", Assert.Single(tree.Children).Response);
        Assert.Single(world.Sent);
    }

    [Fact]
    public async Task Supervisor_can_retry_the_same_binding_but_cannot_replace_the_thread()
    {
        var world = await AgentTaskTestWorld.Create();
        var rootId = await Start(world, new SequenceStepDto([LeadTask(world)], [])).Execute(Administrator);
        var taskId = Assert.Single((await world.GetTaskStateData(rootId)).Agents.Keys);
        var thread = await Bind(world, rootId, taskId);
        var before = world.Store.Written.Count;

        await Bind(world, rootId, taskId, thread);
        await Assert.ThrowsAsync<EventValidationException>(() => Bind(world, rootId, taskId));

        Assert.Equal(before, world.Store.Written.Count);
        Assert.Equal(thread, (await world.GetTaskStateData(rootId)).Agents[taskId].CurrentAttempt.ThreadId);
        await world.RunHooks();
        Assert.Empty(world.Sent);
    }

    [Fact]
    public async Task Parent_must_handle_its_delegated_result_before_the_step_can_advance()
    {
        var world = await AgentTaskTestWorld.Create();
        var rootId = await Start(world, new([LeadTask(world)], []), new([WorkerTask(world)], [])).Execute(Administrator);
        await world.RunHooks();
        var leadThread = await Bind(world, rootId, new TaskId(Assert.Single(world.Sent).TaskId!.Value));
        var delegation = await new SpawnAgentsCommand(world.Handler, world.Reader, world.Callers, world.Targets)
        {
            SessionId = leadThread, Tasks = [new SpawnAgentTaskDto("worker", "Inspect.")]
        }.Execute(world.Lead);
        var childThread = await Bind(world, rootId, new TaskId(Assert.Single(delegation.TaskIds)));
        await Reply(world, leadThread, "Waiting.");
        await Reply(world, childThread, "Inspected.");
        await Reply(world, leadThread, "Still waiting.");
        Assert.Equal(1, (await world.GetTaskStateData(rootId)).CurrentStepNumber);

        var result = Assert.Single(world.Sent.Where(message => message.Kind == AgentQueueMessage.MessageKind));
        Assert.Equal(leadThread, result.ThreadId);
        await world.Hook(leadThread, result.Text!, assistant: false);
        await Reply(world, leadThread, "Ready.");
        Assert.Equal(2, (await world.GetTaskStateData(rootId)).CurrentStepNumber);
        var tree = await new GetTaskTreeQuery(world.Reader) { RootTaskId = rootId }.Execute(Administrator);
        Assert.Equal(2, tree.Children.Count);
        Assert.Equal("Inspected.", Assert.Single(tree.Children[0].Children).Response);
    }

    [Fact]
    public async Task Only_an_administrator_outside_the_sandbox_can_start_a_sequence()
    {
        var world = await AgentTaskTestWorld.Create();
        var command = Start(world, new SequenceStepDto([LeadTask(world)], []));
        var before = world.Store.Written.Count;
        var sandboxAdmin = new Executor
        {
            Id = Administrator.Id, IsAdministrator = true, SandboxSession = world.Supervisor.SandboxSession
        };
        var user = new Executor { Id = world.Lead.Id };

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => command.Execute(user));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => command.Execute(sandboxAdmin));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => command.Execute(world.Supervisor));

        Assert.Equal(before, world.Store.Written.Count);
    }

    [Theory]
    [InlineData("sandbox")]
    [InlineData("agent")]
    [InlineData("prompt")]
    [InlineData("empty step")]
    public async Task An_invalid_later_step_prevents_any_creation_or_dispatch(string invalidField)
    {
        var world = await AgentTaskTestWorld.Create();
        var worker = WorkerTask(world);
        SequenceStepDto invalidStep = invalidField switch
        {
            "sandbox" => new([worker with { SandboxId = Guid.NewGuid() }], []),
            "agent" => new([worker with { AgentId = Guid.NewGuid() }], []),
            "prompt" => new([worker with { Prompt = " " }], []),
            _ => new([], [])
        };
        var command = Start(world, new([LeadTask(world)], []), invalidStep);
        var before = world.Store.Written.Count;

        await Assert.ThrowsAsync<InvalidOperationException>(() => command.Execute(Administrator));
        await world.RunHooks();

        Assert.Equal(before, world.Store.Written.Count);
        Assert.Empty(world.Sent);
    }

    private static StartAgentSequenceCommand Start(AgentTaskTestWorld world, params SequenceStepDto[] steps) =>
        new(world.Handler, world.Reader, new SandboxProjects(world.Handler))
        {
            ProjectId = world.ProjectId.Value, Steps = [.. steps]
        };

    private static SequenceAgentDto LeadTask(AgentTaskTestWorld world) =>
        new(world.SandboxId.Value, world.LeadId, "Build.", false);

    private static SequenceAgentDto WorkerTask(AgentTaskTestWorld world) =>
        new(world.SandboxId.Value, world.WorkerId, "Check.", false);

    private static async Task<Guid> Bind(AgentTaskTestWorld world, Guid rootId, TaskId taskId, Guid? threadId = null)
    {
        var command = new BindAgentTaskThreadCommand(world.Handler, world.Reader)
        {
            RootTaskId = rootId, TaskId = taskId.Value, ThreadId = threadId ?? Guid.NewGuid()
        };
        Assert.True(await command.Execute(world.Supervisor));
        return command.ThreadId;
    }

    private static async Task Reply(AgentTaskTestWorld world, Guid thread, string response)
    {
        await world.Hook(thread, response, assistant: true);
        await world.RunHooks();
    }

    private sealed record EarlierResult(int Step, Guid TaskId, Guid AgentId, string Response);
}
