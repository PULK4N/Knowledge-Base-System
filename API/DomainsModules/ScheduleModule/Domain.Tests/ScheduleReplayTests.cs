using ScheduleModule.Domain.Events;
using TaskModule.Shared;
using static ScheduleModule.Domain.Tests.ScheduleTestStream;

namespace ScheduleModule.Domain.Tests;

public sealed class ScheduleReplayTests
{
    private static readonly TaskId Task1 = new(Guid.Parse("50000000-0000-0000-0000-000000000000"));

    [Fact]
    public async Task Every_change_of_a_repeating_schedule_is_its_own_event_and_moves_the_revision()
    {
        var stream = new ScheduleTestStream();
        var edited = Daily with { Name = "Morning check" };
        var tomorrow = Due.AddDays(1);

        await stream.Write(new ScheduleCreatedV1(Id, Daily, Due));
        await stream.Write(new ScheduleEditedV1(Id, 1, edited, Due));
        await stream.Write(new ScheduleRunStartedV1(Id, 2, Due, Due, false, Task1, tomorrow));
        await stream.Write(new ScheduleRunSkippedV1(Id, 3, tomorrow, tomorrow, "Still active.", tomorrow.AddDays(1)));
        await stream.Write(new SchedulePausedV1(Id, 4));
        Assert.Equal(ScheduleStatus.Paused, (await stream.Replay()).Jobs[Id].Status);
        await stream.Write(new ScheduleResumedV1(Id, 5, tomorrow.AddDays(3)));

        var scheduledJob = (await stream.Replay()).Jobs[Id];
        Assert.Equal(ScheduleStatus.Enabled, scheduledJob.Status);
        Assert.Equal(edited, scheduledJob.Definition);
        Assert.Equal(6u, scheduledJob.Revision);
        Assert.Equal(tomorrow.AddDays(3), scheduledJob.NextRun);
        Assert.Equal(Task1, scheduledJob.LastTaskId);
        Assert.Equal([
            new ScheduleOccurrence(Due, Due, false, Task1, string.Empty),
            new ScheduleOccurrence(tomorrow, tomorrow, false, default, "Still active.")
        ], scheduledJob.History);

        await stream.Write(new ScheduleCancelledV1(Id, 6));
        Assert.Equal(ScheduleStatus.Cancelled, (await stream.Replay()).Jobs[Id].Status);
    }

    [Fact]
    public async Task One_time_schedule_finishes_in_the_same_write_as_its_run_and_other_schedules_keep_their_revision()
    {
        var stream = new ScheduleTestStream();
        var other = new ScheduleId(Guid.NewGuid());
        await stream.Write(new ScheduleCreatedV1(Id, Once, Due), new ScheduleCreatedV1(other, Daily, Due));

        var scheduleStateData = await stream.Write(
            new ScheduleRunStartedV1(Id, 1, Due, Due, false, Task1, Due), new ScheduleFinishedV1(Id));

        Assert.Equal(ScheduleStatus.Finished, scheduleStateData.Jobs[Id].Status);
        Assert.Equal((ScheduleStatus.Enabled, 2u), (scheduleStateData.Jobs[other].Status, scheduleStateData.Jobs[other].Revision));
    }
}
