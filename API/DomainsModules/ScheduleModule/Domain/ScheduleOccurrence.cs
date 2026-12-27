using TaskModule.Shared;

namespace ScheduleModule.Domain;

public sealed record ScheduleOccurrence(
    DateTimeOffset DueAt, DateTimeOffset ProcessedAt, bool Manual, TaskId TaskId, string SkipReason);
