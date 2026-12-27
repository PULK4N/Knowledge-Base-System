using EventSourcing.Shared.Exceptions;
using EventSourcing.Shared.Models;
using IdentityModule.Domain.Events;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using ScheduleModule.Application.Commands;
using ScheduleModule.Domain;
using ScheduleModule.Domain.Events;
using SharedModule.Constants;
using TaskModule.Application.Commands;
using TaskModule.Application.DTOs;
using TaskModule.Domain.Events;
using static TaskModule.Application.Tests.AgentTaskTestWorld;

namespace ScheduleModule.Application.Tests;

public sealed class ScheduleRunTests
{
    [Fact]
    public async Task Due_run_and_its_task_are_one_write_and_missed_times_run_once()
    {
        var world = await ScheduleTestWorld.Create();
        var schedule = await world.Create("0 7 * * *", null);
        world.Clock.Now = world.Clock.Now.AddDays(3).AddHours(2);

        var run = await world.RunDue(schedule.Id);

        Assert.Collection(world.Tasks.Store.Batches.Last(),
            payload => Assert.IsType<ScheduleRunStartedV1>(payload.EventData),
            payload => Assert.IsType<TaskCreatedV1>(payload.EventData),
            payload => Assert.Equal(new TaskStepStartedV1(1), payload.EventData));
        var task = await world.Tasks.GetTaskStateData(run.TaskId!.Value);
        Assert.Equal(("Nightly", world.Tasks.ProjectId, 2), (task.Name, task.ProjectId, task.Steps.Count));
        var scheduledJob = await world.Schedules.Get(schedule.Id);
        Assert.Equal(new DateTimeOffset(2027, 1, 8, 7, 0, 0, TimeSpan.Zero), scheduledJob.NextRun);
        Assert.Equal(run.TaskId, scheduledJob.LastTaskId.Value);

        await world.Tasks.RunHooks();
        Assert.Equal("Build.", Assert.Single(world.Tasks.Sent).Text!.Split("\n\n").Last());
    }

    [Fact]
    public async Task Two_workers_with_the_same_due_schedule_start_one_task()
    {
        var world = await ScheduleTestWorld.Create();
        var schedule = await world.Create("0 7 * * *", null);
        world.Clock.Now = world.Clock.Now.AddHours(1);
        var stale = await world.Schedules.Get(schedule.Id);
        await world.RunDue(schedule.Id);

        // The first task is still running, so remove that reason and test only the lost claim.
        await Assert.ThrowsAsync<EventValidationException>(() => world.Runner.Run(stale, Administrator.Id, manual: false));

        Assert.Single(world.Tasks.Store.Written, payload => payload.EventData is TaskCreatedV1);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Automatic_run_is_skipped_with_a_reason_when_it_cannot_start(bool previousStillActive)
    {
        var world = await ScheduleTestWorld.Create();
        var schedule = await world.Create("0 7 * * *", null);
        world.Clock.Now = world.Clock.Now.AddHours(1);
        if (previousStillActive)
        {
            await world.RunDue(schedule.Id);
            world.Clock.Now = world.Clock.Now.AddDays(1);
        }
        else
            await DeleteWorker(world);

        var run = await world.RunDue(schedule.Id);

        Assert.Null(run.TaskId);
        Assert.NotEmpty(run.SkipReason);
        Assert.IsType<ScheduleRunSkippedV1>(Assert.Single(world.Tasks.Store.Batches.Last()).EventData);
        Assert.True((await world.Schedules.Get(schedule.Id)).NextRun > world.Clock.Now);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task One_time_schedule_finishes_whether_it_started_or_was_skipped(bool unavailable)
    {
        var world = await ScheduleTestWorld.Create();
        var schedule = await world.Create(null, world.Clock.Now.AddHours(1));
        world.Clock.Now = world.Clock.Now.AddHours(2);
        if (unavailable)
            await DeleteWorker(world);

        var run = await world.RunDue(schedule.Id);

        Assert.Equal(unavailable, run.TaskId is null);
        Assert.IsType<ScheduleFinishedV1>(world.Tasks.Store.Batches.Last()[1].EventData);
        Assert.Equal(ScheduleStatus.Finished, (await world.Schedules.Get(schedule.Id)).Status);
    }

    [Fact]
    public async Task Scheduled_script_runs_and_a_failed_run_does_not_block_the_next_one()
    {
        var world = await ScheduleTestWorld.Create();
        var script = new SequenceScriptDto("/repo", "bash", "make", 5);
        var schedule = await world.Save(world.Input("0 7 * * *", null) with { Steps = [new([], [script])] })
            .Execute(Administrator);
        Assert.Equal(script, Assert.Single(Assert.Single(schedule.Steps).Scripts));
        world.Clock.Now = world.Clock.Now.AddHours(1);

        var first = await world.RunDue(schedule.Id);
        await world.Tasks.RunHooks();
        var queued = Assert.Single(world.Tasks.QueuedScripts).Request;
        Assert.Equal((first.TaskId, "make"), (queued.RootTaskId, queued.Script));
        await new ReportScriptEndedCommand(world.Tasks.Handler, world.Tasks.Reader)
        {
            RootTaskId = first.TaskId!.Value, TaskId = queued.Id, Outcome = ScriptOutcome.Failed, ExitCode = 1
        }.Execute(Administrator);
        world.Clock.Now = world.Clock.Now.AddDays(1);

        Assert.NotNull((await world.RunDue(schedule.Id)).TaskId);
    }

    [Fact]
    public async Task Run_now_keeps_the_next_time_and_is_refused_while_a_run_is_active_or_the_page_is_old()
    {
        var world = await ScheduleTestWorld.Create();
        var schedule = await world.Create("0 7 * * *", null);
        RunScheduleCommand Command(uint revision) =>
            new(world.Schedules, world.Runner) { Id = schedule.Id, Revision = revision };

        var run = await Command(schedule.Revision).Execute(Administrator);

        Assert.True(run.Manual);
        var scheduledJob = await world.Schedules.Get(schedule.Id);
        Assert.Equal(schedule.Upcoming[0], scheduledJob.NextRun);
        await Assert.ThrowsAsync<InvalidOperationException>(() => Command(schedule.Revision).Execute(Administrator));
        await Assert.ThrowsAsync<InvalidOperationException>(() => Command(scheduledJob.Revision).Execute(Administrator));
        Assert.Single((await world.Schedules.Get(schedule.Id)).History);
    }

    [Fact]
    public async Task Worker_starts_due_schedules_and_leaves_paused_and_future_ones()
    {
        var world = await ScheduleTestWorld.Create();
        var due = await world.Create("0 7 * * *", null);
        var paused = await world.Change(await world.Create("0 7 * * *", null), ScheduleStatus.Paused);
        var future = await world.Create(null, world.Clock.Now.AddDays(5));
        world.Clock.Now = world.Clock.Now.AddHours(1);
        await using var services = new ServiceCollection()
            .AddScoped(_ => world.Schedules).AddScoped(_ => world.Runner).BuildServiceProvider();
        using var worker = new ScheduleWorker(services.GetRequiredService<IServiceScopeFactory>(), world.Clock,
            NullLogger<ScheduleWorker>.Instance);

        await worker.StartAsync(CancellationToken.None);
        for (var attempt = 0; attempt < 100 && (await world.Schedules.Get(due.Id)).History.Count == 0; attempt++)
            await Task.Delay(20);
        await worker.StopAsync(CancellationToken.None);

        Assert.NotEqual(default, Assert.Single((await world.Schedules.Get(due.Id)).History).TaskId);
        Assert.Empty((await world.Schedules.Get(paused.Id)).History);
        Assert.Empty((await world.Schedules.Get(future.Id)).History);
    }

    private static Task DeleteWorker(ScheduleTestWorld world) =>
        world.Tasks.Handler.ExecuteEvents(EventPayload.Create(Administrator.Id,
            AggregateId.FromDatabaseGuid(world.Tasks.WorkerId), StateMachineIds.Identity, new AgentDeletedV1()));
}
