using TaskModule.Shared;

namespace ScheduleModule.Domain;

public sealed class ScheduledJob
{
    public required ScheduleId Id { get; init; }
    public required ScheduleDefinition Definition { get; set; }
    public ScheduleStatus Status { get; set; }
    public uint Revision { get; set; }
    public DateTime UpdatedAt { get; set; }
    public DateTimeOffset NextRun { get; set; }
    public TaskId LastTaskId { get; set; }
    public List<ScheduleOccurrence> History { get; } = [];
}
