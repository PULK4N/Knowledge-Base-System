using EventSourcing.Shared.Models;
using FeatureModule.Application.DTOs;
using FeatureModule.Domain;
using FeatureModule.Domain.Models;

namespace FeatureModule.Application.Tests;

public sealed class FeatureDtoTests
{
    [Theory]
    [InlineData("cccccccc-cccc-cccc-cccc-cccccccccccc", false, "Codex agent", "Codex agent")]
    [InlineData(null, true, null, "Unknown")]
    public void FromStateData_MapsMemoryHistory(
        string? memoryId,
        bool isUserOriginated,
        string? knownExecutorName,
        string expectedExecutorName
    )
    {
        var memoryGuid = memoryId is null
            ? SharedModule.Constants.MemoryAggregateIds.User
            : Guid.Parse(memoryId);
        var executorGuid = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
        var executorNames = knownExecutorName is null
            ? new Dictionary<Guid, string>()
            : new Dictionary<Guid, string> { [executorGuid] = knownExecutorName };
        var timestamp = new DateTime(2026, 9, 23, 8, 0, 0, DateTimeKind.Utc);
        var state = new FeatureStateData(
            AggregateId.FromDatabaseGuid(
                Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa")
            )
        );
        state.MemoryHistory.Add(
            new MemoryHistoryRecord(
                "FeatureAddedV2",
                timestamp,
                EventExecutor.FromDatabaseGuid(executorGuid),
                AggregateId.FromDatabaseGuid(memoryGuid)
            )
        );

        var history = Assert.Single(FeatureDto.FromStateData(state, executorNames).MemoryHistory);

        Assert.Equal(
            new FeatureMemoryHistoryDto(
                "FeatureAddedV2",
                timestamp,
                memoryGuid,
                isUserOriginated,
                expectedExecutorName
            ),
            history
        );
    }
}
