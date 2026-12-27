using ActionModule.Shared;
using ActionModule.Shared.Models;
using EventSourcing.Shared.Exceptions;
using ScheduleModule.Application.Commands;
using ScheduleModule.Application.Queries;
using ScheduleModule.Domain;
using ScheduleModule.Domain.Events;
using static TaskModule.Application.Tests.AgentTaskTestWorld;

namespace ScheduleModule.Application.Tests;

public sealed class ScheduleCommandTests
{
    [Fact]
    public async Task Create_edit_pause_resume_and_cancel_write_their_own_events()
    {
        var world = await ScheduleTestWorld.Create();
        var before = world.Tasks.Store.Written.Count;
        var created = await world.Create("0 7 * * *", null);
        var edit = world.Save(world.Input("30 7 * * *", null) with { Name = "Renamed" });
        edit.Id = created.Id;
        edit.Revision = created.Revision;
        var edited = await edit.Execute(Administrator);
        var paused = await world.Change(edited, ScheduleStatus.Paused);
        world.Clock.Now = world.Clock.Now.AddDays(2);
        var resumed = await world.Change(paused, ScheduleStatus.Enabled);
        var cancelled = await world.Change(resumed, ScheduleStatus.Cancelled);

        Assert.Equal([typeof(ScheduleCreatedV1), typeof(ScheduleEditedV1), typeof(SchedulePausedV1),
                typeof(ScheduleResumedV1), typeof(ScheduleCancelledV1)],
            world.Tasks.Store.Written.Skip(before).Select(payload => payload.EventData.GetType()));
        Assert.Equal(("Nightly", 3, 2), (created.Name, created.Upcoming.Count, created.Steps.Count));
        Assert.Equal("Renamed", edited.Name);
        Assert.Empty(paused.Upcoming);
        Assert.Equal(new DateTimeOffset(2027, 1, 6, 7, 30, 0, TimeSpan.Zero), resumed.Upcoming[0]);
        Assert.Equal("Cancelled", cancelled.Status);
        await Assert.ThrowsAsync<EventValidationException>(() => world.Change(cancelled, ScheduleStatus.Enabled));
        await Assert.ThrowsAsync<EventValidationException>(() => world.Change(edited, ScheduleStatus.Paused));
    }

    [Fact]
    public async Task One_time_schedule_keeps_a_time_missed_while_paused()
    {
        var world = await ScheduleTestWorld.Create();
        var runAt = world.Clock.Now.AddHours(1);
        var paused = await world.Change(await world.Create(null, runAt), ScheduleStatus.Paused);
        world.Clock.Now = runAt.AddHours(5);

        Assert.Equal([runAt], (await world.Change(paused, ScheduleStatus.Enabled)).Upcoming);
    }

    [Theory]
    [InlineData("0 7 * * *", 1)]
    [InlineData(null, null)]
    [InlineData(null, -1)]
    [InlineData("every day", null)]
    public async Task Unusable_time_writes_nothing(string? cron, int? runInHours)
    {
        var world = await ScheduleTestWorld.Create();
        var before = world.Tasks.Store.Written.Count;
        DateTimeOffset? runAt = runInHours is { } hours ? world.Clock.Now.AddHours(hours) : null;

        await Assert.ThrowsAsync<InvalidOperationException>(() => world.Create(cron, runAt));

        Assert.Equal(before, world.Tasks.Store.Written.Count);
    }

    [Fact]
    public async Task Lists_filter_search_and_page_and_history_is_newest_first()
    {
        var world = await ScheduleTestWorld.Create();
        var first = await world.Create("0 7 * * *", null);
        var second = await world.Change(await world.Save(world.Input("0 9 * * *", null) with { Name = "Weekly" })
            .Execute(Administrator), ScheduleStatus.Paused);
        ListSchedulesQuery Query() => new(world.Schedules);

        Assert.Equal([second.Id, first.Id], (await Query().Execute(Administrator)).Items.Select(item => item.Id));
        Assert.All((await Query().Execute(Administrator)).Items, item => Assert.Empty(item.Steps));
        Assert.Equal(first.Id, await Single(q => q.Search = "NIGHT"));
        Assert.Equal(second.Id, await Single(q => q.Status = ScheduleStatus.Paused));
        Assert.Equal(first.Id, await Single(q => { q.Page = 2; q.PageSize = 1; }));
        var other = Query();
        other.ProjectId = Guid.NewGuid();
        Assert.Empty((await other.Execute(Administrator)).Items);

        world.Clock.Now = world.Clock.Now.AddHours(1);
        await world.RunDue(first.Id);
        world.Clock.Now = world.Clock.Now.AddDays(1);
        await world.RunDue(first.Id);
        var history = await new ListScheduleRunsQuery(world.Schedules) { Id = first.Id }.Execute(Administrator);
        Assert.Equal([true, false], history.Items.Select(run => run.TaskId is null));

        async Task<Guid> Single(System.Action<ListSchedulesQuery> filter)
        {
            var query = Query();
            filter(query);
            return Assert.Single((await query.Execute(Administrator)).Items).Id;
        }
    }

    [Theory]
    [InlineData("list")]
    [InlineData("get")]
    [InlineData("runs")]
    [InlineData("preview")]
    [InlineData("save")]
    [InlineData("status")]
    [InlineData("run")]
    public async Task Sandbox_agents_and_ordinary_users_are_refused(string action)
    {
        var world = await ScheduleTestWorld.Create();
        var before = world.Tasks.Store.Written.Count;
        Task Run(Executor executor) => action switch
        {
            "list" => new ListSchedulesQuery(world.Schedules).Execute(executor),
            "get" => new GetScheduleQuery(world.Schedules).Execute(executor),
            "runs" => new ListScheduleRunsQuery(world.Schedules).Execute(executor),
            "preview" => new PreviewScheduleQuery(world.Clock).Execute(executor),
            "save" => world.Save(world.Input("0 7 * * *", null)).Execute(executor),
            "status" => new ChangeScheduleStatusCommand(world.Schedules, world.Clock).Execute(executor),
            _ => new RunScheduleCommand(world.Schedules, world.Runner).Execute(executor)
        };

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => Run(world.Tasks.Lead));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => Run(new Executor { Id = Administrator.Id }));
        Assert.Equal(before, world.Tasks.Store.Written.Count);
    }
}
