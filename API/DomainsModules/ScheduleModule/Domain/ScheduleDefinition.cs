using System.Collections.Immutable;
using ProjectModule.Shared;

namespace ScheduleModule.Domain;

/// <summary>An empty cron expression means the job runs once, at its first due time.</summary>
public sealed record ScheduleDefinition(
    string Name, ProjectId ProjectId, string Cron, string TimeZone, ImmutableArray<ScheduledStep> Steps);
