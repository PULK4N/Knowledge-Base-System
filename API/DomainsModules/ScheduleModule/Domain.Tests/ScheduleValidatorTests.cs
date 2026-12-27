using EventSourcing.Shared.Exceptions;
using EventSourcing.Shared.Interfaces;
using ProjectModule.Shared;
using ScheduleModule.Domain.Events;
using ScheduleModule.Domain.Validators;
using TaskModule.Shared;
using static ScheduleModule.Domain.Tests.ScheduleTestStream;

namespace ScheduleModule.Domain.Tests;

public sealed class ScheduleValidatorTests
{
    private static readonly TaskId Task1 = new(Guid.Parse("50000000-0000-0000-0000-000000000000"));
    private static readonly DateTimeOffset Later = Due.AddDays(1);
    private static readonly ScheduleCreatedV1 Created = new(Id, Daily, Due);
    private static readonly ScheduleCreatedV1 CreatedOnce = new(Id, Once, Due);
    private static readonly ScheduledScript Script = new("/repo", "bash", "make", 60);
    private static readonly SchedulePausedV1 Paused = new(Id, 1);
    private static readonly ScheduleCancelledV1 Cancelled = new(Id, 1);

    public static TheoryData<IEvent[], IEvent, string> RejectedChanges => new()
    {
        { [Created], Created, nameof(ScheduleCanBeCreatedValidator) },
        { [Created], new ScheduleCreatedV1(default, Daily, Due), nameof(ScheduleCanBeCreatedValidator) },
        { [Created], New(Daily with { Name = " " }), nameof(ScheduleCanBeCreatedValidator) },
        { [Created], New(Daily with { ProjectId = default }), nameof(ScheduleCanBeCreatedValidator) },
        { [Created], New(Daily with { TimeZone = "" }), nameof(ScheduleCanBeCreatedValidator) },
        { [Created], New(Daily with { Steps = [] }), nameof(ScheduleCanBeCreatedValidator) },
        { [Created], New(Daily with { Steps = [new([], [])] }), nameof(ScheduleCanBeCreatedValidator) },
        { [Created], New(Daily with { Steps = [new([], [Script with { RepositoryPath = "" }])] }), nameof(ScheduleCanBeCreatedValidator) },
        { [Created], New(Daily with { Steps = [new([], [Script with { Shell = "" }])] }), nameof(ScheduleCanBeCreatedValidator) },
        { [Created], New(Daily with { Steps = [new([], [Script with { Script = " " }])] }), nameof(ScheduleCanBeCreatedValidator) },
        { [Created], New(Daily with { Steps = [new([], [Script with { TimeoutMinutes = 0 }])] }), nameof(ScheduleCanBeCreatedValidator) },
        { [Created], new ScheduleEditedV1(Id, 0, Daily, Due), nameof(ScheduleCanBeEditedValidator) },
        { [Created], new ScheduleEditedV1(new(Guid.NewGuid()), 1, Daily, Due), nameof(ScheduleCanBeEditedValidator) },
        { [Created], new ScheduleEditedV1(Id, 1, Daily with { ProjectId = new ProjectId(Guid.NewGuid()) }, Due), nameof(ScheduleCanBeEditedValidator) },
        { [Created], new ScheduleEditedV1(Id, 1, Daily, default), nameof(ScheduleCanBeEditedValidator) },
        { [Created, Cancelled], new ScheduleEditedV1(Id, 2, Daily, Due), nameof(ScheduleCanBeEditedValidator) },
        { [Created, Paused], new SchedulePausedV1(Id, 2), nameof(ScheduleCanBePausedValidator) },
        { [Created], new SchedulePausedV1(Id, 9), nameof(ScheduleCanBePausedValidator) },
        { [Created], new ScheduleResumedV1(Id, 1, Later), nameof(ScheduleCanBeResumedValidator) },
        { [Created, Paused], new ScheduleResumedV1(Id, 2, default), nameof(ScheduleCanBeResumedValidator) },
        { [Created, Cancelled], new ScheduleCancelledV1(Id, 2), nameof(ScheduleCanBeCancelledValidator) },
        { [Created], Started(9, Due, Due, false, Later), nameof(ScheduleRunCanStartValidator) },
        { [Created], Started(1, Due, Due, false, Later) with { TaskId = default }, nameof(ScheduleRunCanStartValidator) },
        { [Created], Started(1, Due, Due.AddSeconds(-1), false, Later), nameof(ScheduleRunCanStartValidator) },
        { [Created], Started(1, Due.AddMinutes(-1), Due, false, Later), nameof(ScheduleRunCanStartValidator) },
        { [Created], Started(1, Due, Due, false, Due), nameof(ScheduleRunCanStartValidator) },
        { [Created, Paused], Started(2, Due, Due, false, Later), nameof(ScheduleRunCanStartValidator) },
        { [Created], Started(1, Due, Due, true, Later), nameof(ScheduleRunCanStartValidator) },
        { [Created], new ScheduleRunSkippedV1(Id, 1, Due, Due, " ", Later), nameof(ScheduleRunCanBeSkippedValidator) },
        { [Created], new ScheduleRunSkippedV1(Id, 1, Later, Later, "Busy.", Later.AddDays(1)), nameof(ScheduleRunCanBeSkippedValidator) },
        { [CreatedOnce], new ScheduleFinishedV1(Id), nameof(ScheduleCanBeFinishedValidator) },
        { [CreatedOnce, Started(1, Due, Due, true, Due)], new ScheduleFinishedV1(Id), nameof(ScheduleCanBeFinishedValidator) },
        { [Created, Started(1, Due, Due, false, Later)], new ScheduleFinishedV1(Id), nameof(ScheduleCanBeFinishedValidator) }
    };

    [Theory]
    [MemberData(nameof(RejectedChanges))]
    public async Task Refused_change_writes_nothing(IEvent[] history, IEvent change, string validatorName)
    {
        var stream = new ScheduleTestStream();
        await stream.Write(history);

        var failure = await Assert.ThrowsAsync<EventValidationException>(() => stream.Write(change));

        Assert.Contains(failure.ValidationResults, result => result.ValidatorName == validatorName);
        Assert.Equal(history, stream.Written.Select(payload => payload.EventData));
    }

    [Fact]
    public async Task Step_with_only_a_script_is_accepted()
    {
        var created = New(Daily with { Steps = [new([], [Script])] });

        var state = await new ScheduleTestStream().Write(created);

        Assert.Equal(Script, state.Jobs[created.Id].Definition.Steps[0].Scripts[0]);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Manual_run_keeps_the_next_time_even_while_paused(bool paused)
    {
        var stream = new ScheduleTestStream();
        await stream.Write(paused ? [Created, Paused] : [Created]);

        var state = await stream.Write(Started(paused ? 2u : 1u, Due.AddHours(-3), Due.AddHours(-3), true, Due));

        Assert.Equal(Due, state.Jobs[Id].NextRun);
        Assert.Equal(paused ? ScheduleStatus.Paused : ScheduleStatus.Enabled, state.Jobs[Id].Status);
    }

    private static ScheduleCreatedV1 New(ScheduleDefinition definition) => new(new(Guid.NewGuid()), definition, Due);

    private static ScheduleRunStartedV1 Started(
        uint revision, DateTimeOffset dueAt, DateTimeOffset processedAt, bool manual, DateTimeOffset nextRun) =>
        new(Id, revision, dueAt, processedAt, manual, Task1, nextRun);
}
