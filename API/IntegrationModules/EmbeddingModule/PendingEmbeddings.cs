using EventSourcing.Shared.Models;

namespace EmbeddingModule;

public sealed record PendingEmbeddingText(AggregateId AggregateId, string Text);

/// <summary>
/// The texts of one projection write that have no embedding yet. Writing it replaces everything
/// these aggregates were waiting for in this projector, so an empty list clears them.
/// </summary>
public sealed record PendingEmbeddingBatch(
    string ProjectorName,
    string StateMachineId,
    List<AggregateId> AggregateIds,
    List<PendingEmbeddingText> Texts
);

/// <summary>One aggregate whose projector must run again once its texts are embedded.</summary>
public sealed record PendingEmbeddingOwner(
    string ProjectorName,
    string StateMachineId,
    AggregateId AggregateId
);

public interface IPendingEmbeddingRepository
{
    Task Replace(PendingEmbeddingBatch batch, CancellationToken cancellationToken);

    Task<List<PendingEmbeddingOwner>> ReadOwners(CancellationToken cancellationToken);

    Task<List<string>> ReadTexts(PendingEmbeddingOwner owner, CancellationToken cancellationToken);
}
