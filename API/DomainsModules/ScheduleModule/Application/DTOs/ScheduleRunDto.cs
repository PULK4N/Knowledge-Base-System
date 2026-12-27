using ScheduleModule.Domain;

namespace ScheduleModule.Application.DTOs;

public sealed record ScheduleRunDto(
    DateTimeOffset DueAt, DateTimeOffset ProcessedAt, bool Manual, Guid? TaskId, string SkipReason)
{
    public static ScheduleRunDto FromOccurrence(ScheduleOccurrence occurrence) =>
        new(occurrence.DueAt, occurrence.ProcessedAt, occurrence.Manual,
            occurrence.TaskId == default ? null : occurrence.TaskId.Value, occurrence.SkipReason);
}
