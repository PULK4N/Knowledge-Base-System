using ScheduleModule.Domain;
using TaskModule.Application.DTOs;

namespace ScheduleModule.Application.DTOs;

public sealed record ScheduleDto(
    Guid Id, uint Revision, string Name, Guid ProjectId, string Status, string Cron, string TimeZone,
    DateTimeOffset? RunAt, List<DateTimeOffset> Upcoming, DateTime UpdatedAt, ScheduleRunDto? LastRun,
    Guid? LastTaskId, List<SequenceStepDto> Steps)
{
    public static ScheduleDto FromStateData(ScheduledJob scheduledJob, bool includeSteps)
    {
        var definition = scheduledJob.Definition;
        var upcoming = new List<DateTimeOffset>();
        if (scheduledJob.Status == ScheduleStatus.Enabled)
        {
            upcoming.Add(scheduledJob.NextRun);
            if (definition.Cron.Length > 0)
                upcoming.AddRange(ScheduleCalendar.Upcoming(definition.Cron, definition.TimeZone, scheduledJob.NextRun, 2));
        }

        return new ScheduleDto(scheduledJob.Id.Value, scheduledJob.Revision, definition.Name, definition.ProjectId.Value,
            scheduledJob.Status.ToString(), definition.Cron, definition.TimeZone,
            definition.Cron.Length == 0 ? scheduledJob.NextRun : null, upcoming, scheduledJob.UpdatedAt,
            scheduledJob.History.LastOrDefault() is { } last ? ScheduleRunDto.FromOccurrence(last) : null,
            scheduledJob.LastTaskId == default ? null : scheduledJob.LastTaskId.Value,
            includeSteps ? ScheduleInput.ToSteps(definition) : []);
    }
}
