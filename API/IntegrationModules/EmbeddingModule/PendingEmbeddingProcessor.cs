using EventSourcing.Persistence.Interfaces;
using EventSourcing.Shared.Models;
using SharedModule.Constants;
using SharedModule.DistributedMessaging.Projections;

namespace EmbeddingModule;

/// <summary>
/// Embeds the waiting texts of one aggregate into the cache, then asks its projector to run again.
/// The projector finds every embedding in the cache and clears the waiting texts itself, so they
/// stay for the next run when anything here fails.
/// </summary>
public sealed class PendingEmbeddingProcessor(
    IPendingEmbeddingRepository pendingEmbeddings,
    CachedProjectionEmbeddingGenerator embeddingGenerator,
    EmbeddingOptions options,
    IOutbox outbox
)
{
    public async Task Process(PendingEmbeddingOwner owner, CancellationToken cancellationToken)
    {
        var texts = await pendingEmbeddings.ReadTexts(owner, cancellationToken);
        if (texts.Count == 0)
            return;

        // Every chunk is cached on its own, so a failure keeps the work done before it.
        foreach (var chunk in texts.Chunk(options.BatchSize))
            await embeddingGenerator.Generate(chunk, cancellationToken);

        var stateInfo = StateInfo.Create(new object(), owner.StateMachineId, owner.AggregateId);
        stateInfo.LastExecutedPayloads =
        [
            EventPayload.Create(
                EventExecutor.FromDatabaseGuid(StateDataAggregateIds.AdministratorAccount),
                owner.AggregateId,
                owner.StateMachineId,
                new ProjectionRefreshRequested([owner.ProjectorName])
            )
        ];
        await outbox.Write(new Dictionary<AggregateId, StateInfo> { [owner.AggregateId] = stateInfo });
    }
}
