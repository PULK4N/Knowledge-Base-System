using ActionModule.Shared;
using ActionModule.Shared.Models;
using EventSourcing.Shared.Interfaces;
using ScheduleModule.Application.DTOs;
using ScheduleModule.Domain;
using ScheduleModule.Domain.Events;

namespace ScheduleModule.Application.Commands;

public sealed class ChangeScheduleStatusCommand(Schedules schedules, TimeProvider clock) : Command<ScheduleDto>
{
    public Guid Id { get; set; }
    public uint Revision { get; set; }
    public ScheduleStatus Status { get; set; }

    public override Task<bool> IsAuthorized(Executor executor) => Schedules.CanManage(executor);

    protected override async Task<ScheduleDto> ExecuteInternal(Executor executor)
    {
        var scheduledJob = await schedules.Get(Id);
        IEvent change = Status switch
        {
            ScheduleStatus.Paused => new SchedulePausedV1(scheduledJob.Id, Revision),
            ScheduleStatus.Enabled => new ScheduleResumedV1(scheduledJob.Id, Revision, ResumeAt(scheduledJob)),
            ScheduleStatus.Cancelled => new ScheduleCancelledV1(scheduledJob.Id, Revision),
            _ => throw new InvalidOperationException("Pause, resume or cancel the schedule.")
        };
        var updated = await schedules.Save(executor.Id, scheduledJob.Id, change);
        return ScheduleDto.FromStateData(updated, includeSteps: false);
    }

    /// <summary>A one-time schedule keeps its due time, so a time missed while paused runs at once.</summary>
    private DateTimeOffset ResumeAt(ScheduledJob scheduledJob)
    {
        var definition = scheduledJob.Definition;
        return definition.Cron.Length == 0
            ? scheduledJob.NextRun
            : ScheduleCalendar.Upcoming(definition.Cron, definition.TimeZone, clock.GetUtcNow(), 1)[0];
    }
}
