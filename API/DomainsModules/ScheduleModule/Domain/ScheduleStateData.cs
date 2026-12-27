using EventSourcing.Shared.Models;

namespace ScheduleModule.Domain;

public sealed class ScheduleStateData(AggregateId id) : ISharedStateData
{
    public AggregateId Id { get; init; } = id;
    public bool IsDeleted { get; set; }
    public Dictionary<ScheduleId, ScheduledJob> Jobs { get; } = [];
}
