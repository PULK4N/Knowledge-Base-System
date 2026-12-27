using ActionModule.Shared.Models;
using ProjectModule.Application;
using SandboxModule.Shared;
using TaskModule.Application.Commands;
using TaskModule.Application.DTOs;
using TaskModule.Application.Queries;
using TaskModule.Domain;
using TaskModule.Domain.Events;
using TaskModule.Shared;
using static TaskModule.Application.Tests.AgentTaskTestWorld;

namespace TaskModule.Application.Tests;

public sealed class ScriptSequenceTests
{
    private static readonly SequenceScriptDto Build = new("/repo", "bash", "make", 5);

    [Fact]
    public async Task Scripts_are_queued_for_the_runner_when_their_step_starts_and_only_once()
    {
        var world = await AgentTaskTestWorld.Create();
        var rootId = await Start(world, new([], [Build, Build with { Script = "make docs" }]), new([], [Build]))
            .Execute(Administrator);
        await world.RunHooks();

        var state = await world.GetTaskStateData(rootId);
        Assert.Equal(state.Steps[0].ScriptIds.Select(id => id.Value), world.QueuedScripts.Select(item => item.Request.Id));
        var (queue, request) = world.QueuedScripts[0];
        Assert.Equal(HostActionQueue.ForRepository("/repo"), queue);
        Assert.Equal((rootId, "/repo", "bash", "make", 300d, false),
            (request.RootTaskId, request.RepositoryPath, request.Shell, request.Script, request.TimeoutSeconds, request.SendResult));
        Assert.Equal($".sandbox/script_{request.Id}", request.OutputFolder);

        Assert.True(await Started(world, rootId, request.Id).Execute(Administrator));
        Assert.False(await Started(world, rootId, request.Id).Execute(Administrator));
        var stepStarted = world.Store.Written.Single(payload => payload.EventData is TaskStepStartedV1);
        await world.QueueScripts(stepStarted);
        Assert.Equal(world.QueuedScripts[1].Request.Id, world.QueuedScripts[2].Request.Id);
        Assert.Equal(3, world.QueuedScripts.Count);
    }

    [Fact]
    public async Task Next_step_waits_for_the_agent_and_the_script_and_its_agent_receives_both_results()
    {
        var world = await AgentTaskTestWorld.Create();
        var rootId = await Start(world, new([Agent(world)], [Build]),
            new([Agent(world) with { IncludeEarlierResults = true }], [])).Execute(Administrator);
        await world.RunHooks();
        var scriptId = world.QueuedScripts.Single().Request.Id;

        await Reply(world, rootId, world.Sent[0].TaskId!.Value, "Reviewed.");
        Assert.Equal(1, (await world.GetTaskStateData(rootId)).CurrentStepNumber);
        Assert.True(await Ended(world, rootId, scriptId, ScriptOutcome.Succeeded, "built\0 ok").Execute(Administrator));
        await world.RunHooks();

        Assert.Collection(world.Store.Batches.Last(),
            payload => Assert.Equal(new ScriptTaskSucceededV1(new TaskId(scriptId), "built ok"), payload.EventData),
            payload => Assert.Equal(new TaskStepStartedV1(2), payload.EventData));
        var prompt = world.Sent.Last().Text!;
        Assert.Contains("Reviewed.", prompt);
        Assert.Contains("\"ScriptOutput\":\"built ok\"", prompt);
        Assert.Contains($".sandbox/script_{scriptId}/output.log", prompt);
    }

    [Theory]
    [InlineData(ScriptOutcome.Failed, ScriptTaskStatus.Failed, 3)]
    [InlineData(ScriptOutcome.TimedOut, ScriptTaskStatus.TimedOut, 0)]
    [InlineData(ScriptOutcome.CouldNotStart, ScriptTaskStatus.CouldNotStart, 0)]
    [InlineData(ScriptOutcome.Interrupted, ScriptTaskStatus.Interrupted, 0)]
    public async Task Unsuccessful_script_ends_the_sequence_after_its_step(
        ScriptOutcome outcome, ScriptTaskStatus status, int exitCode)
    {
        var world = await AgentTaskTestWorld.Create();
        var rootId = await Start(world, new([Agent(world)], [Build]), new([], [Build])).Execute(Administrator);
        await world.RunHooks();
        var scriptId = world.QueuedScripts.Single().Request.Id;

        await Ended(world, rootId, scriptId, outcome, "no").Execute(Administrator);
        Assert.Equal(TaskRunStatus.Running, (await world.GetTaskStateData(rootId)).Status);
        await Reply(world, rootId, world.Sent[0].TaskId!.Value, "Reviewed.");

        Assert.IsType<TaskSequenceFailedV1>(world.Store.Batches.Last().Last().EventData);
        Assert.False(await Ended(world, rootId, scriptId, outcome, "again").Execute(Administrator));
        Assert.Single(world.QueuedScripts);
        var tree = await new GetTaskTreeQuery(world.Reader) { RootTaskId = rootId }.Execute(Administrator);
        Assert.Equal((true, true, 1), (tree.IsCompleted, tree.IsFailed, tree.CurrentStepNumber));
        Assert.Equal([1, 2], tree.Scripts.Select(script => script.StepNumber));
        var ended = tree.Scripts[0];
        Assert.Equal((scriptId, status, exitCode, "no"), (ended.TaskId, ended.Status, ended.ExitCode, ended.Output));
        Assert.Equal(ScriptTaskStatus.Waiting, tree.Scripts[1].Status);
    }

    [Fact]
    public async Task Last_successful_script_completes_the_sequence_and_long_output_keeps_its_end()
    {
        var world = await AgentTaskTestWorld.Create();
        var rootId = await Start(world, new SequenceStepDto([], [Build])).Execute(Administrator);
        await world.RunHooks();
        var scriptId = world.QueuedScripts.Single().Request.Id;

        await Ended(world, rootId, scriptId, ScriptOutcome.Succeeded,
            new string('x', ReportScriptEndedCommand.MaxOutputLength) + "end").Execute(Administrator);

        var state = await world.GetTaskStateData(rootId);
        Assert.Equal(TaskRunStatus.Completed, state.Status);
        var output = state.Scripts[new TaskId(scriptId)].Output;
        Assert.Equal(ReportScriptEndedCommand.MaxOutputLength, output.Length);
        Assert.EndsWith("end", output);
    }

    [Theory]
    [InlineData("/elsewhere", "bash", "make", 5)]
    [InlineData("/repo", "sh", "make", 5)]
    [InlineData("/repo", "bash", " ", 5)]
    [InlineData("/repo", "bash", "make", 0)]
    public async Task Invalid_script_creates_nothing(string repositoryPath, string shell, string script, int minutes)
    {
        var world = await AgentTaskTestWorld.Create();
        var before = world.Store.Written.Count;

        await Assert.ThrowsAsync<InvalidOperationException>(() => Start(world,
            new SequenceStepDto([], [new(repositoryPath, shell, script, minutes)])).Execute(Administrator));

        Assert.Equal(before, world.Store.Written.Count);
    }

    [Fact]
    public async Task Only_an_administrator_outside_a_sandbox_reports_scripts()
    {
        var world = await AgentTaskTestWorld.Create();
        var rootId = await Start(world, new SequenceStepDto([], [Build])).Execute(Administrator);
        await world.RunHooks();
        var scriptId = world.QueuedScripts.Single().Request.Id;
        var before = world.Store.Written.Count;
        var sandboxAdministrator = new Executor
        {
            Id = Administrator.Id, IsAdministrator = true, SandboxSession = world.Supervisor.SandboxSession
        };

        foreach (var executor in new List<Executor> { world.Lead, sandboxAdministrator })
        {
            await Assert.ThrowsAsync<UnauthorizedAccessException>(() => Started(world, rootId, scriptId).Execute(executor));
            await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
                Ended(world, rootId, scriptId, ScriptOutcome.Succeeded, "").Execute(executor));
        }

        Assert.Equal(before, world.Store.Written.Count);
    }

    private static StartAgentSequenceCommand Start(AgentTaskTestWorld world, params SequenceStepDto[] steps) =>
        new(world.Handler, world.Reader, new SandboxProjects(world.Handler))
        {
            ProjectId = world.ProjectId.Value, Steps = [.. steps]
        };

    private static SequenceAgentDto Agent(AgentTaskTestWorld world) =>
        new(world.SandboxId.Value, world.WorkerId, "Check.", false);

    private static ReportScriptStartedCommand Started(AgentTaskTestWorld world, Guid rootId, Guid scriptId) =>
        new(world.Handler, world.Reader) { RootTaskId = rootId, TaskId = scriptId };

    private static ReportScriptEndedCommand Ended(
        AgentTaskTestWorld world, Guid rootId, Guid scriptId, ScriptOutcome outcome, string output) =>
        new(world.Handler, world.Reader)
        {
            RootTaskId = rootId, TaskId = scriptId, Outcome = outcome, ExitCode = 3, Output = output
        };

    private static async Task Reply(AgentTaskTestWorld world, Guid rootId, Guid taskId, string response)
    {
        var bind = new BindAgentTaskThreadCommand(world.Handler, world.Reader)
        {
            RootTaskId = rootId, TaskId = taskId, ThreadId = Guid.NewGuid()
        };
        await bind.Execute(world.Supervisor);
        await world.Hook(bind.ThreadId, response, assistant: true);
        await world.RunHooks();
    }
}
