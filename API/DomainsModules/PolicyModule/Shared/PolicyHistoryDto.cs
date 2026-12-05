using IdentityModule.Shared;

namespace PolicyModule.Shared;

public sealed record PolicyHistoryDto(
    Guid PolicyId,
    string Title,
    string Description,
    IReadOnlyCollection<PolicyMemoryHistoryDto> MemoryHistory
)
{
    public static PolicyHistoryDto FromModel(
        Policy policy,
        IEnumerable<MemoryHistoryRecord> history,
        IReadOnlyDictionary<Guid, string> executorNames
    ) =>
        new(
            policy.PolicyId.Value,
            policy.Title,
            policy.Description,
            history
                .Where(record => record.PolicyId == policy.PolicyId)
                .Select(record => PolicyMemoryHistoryDto.FromModel(record, executorNames))
                .ToList()
        );
}

public sealed record PolicyMemoryHistoryDto(
    string EventName,
    DateTime Timestamp,
    Guid MemoryId,
    bool IsUserOriginated,
    string ExecutorName
)
{
    public static PolicyMemoryHistoryDto FromModel(
        MemoryHistoryRecord record,
        IReadOnlyDictionary<Guid, string> executorNames
    ) =>
        new(
            record.EventName,
            record.Timestamp,
            record.AggregateId.Value,
            record.AggregateId.Value == SharedModule.Constants.MemoryAggregateIds.User,
            executorNames.NameOrUnknown(record.Executor.Value)
        );
}
