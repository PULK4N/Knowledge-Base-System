using EmbeddingModule;
using EventSourcing.Persistence;
using EventSourcing.Shared.Models;
using Microsoft.EntityFrameworkCore;

namespace PostgreSqlModule;

internal sealed class PostgreSqlPendingEmbeddingRepository(
    EventSourcingDbContext dbContext,
    EmbeddingOptions options
) : IPendingEmbeddingRepository
{
    public async Task Replace(PendingEmbeddingBatch batch, CancellationToken cancellationToken)
    {
        var aggregateIds = batch.AggregateIds
            .Select(aggregateId => aggregateId.Value)
            .Distinct()
            .ToList();
        var entries = batch.Texts
            .Select(
                pending => new PendingEmbeddingEntry
                {
                    ProjectorName = batch.ProjectorName,
                    AggregateId = pending.AggregateId.Value,
                    TextHash = EmbeddingTextHash.Create(options.Model, pending.Text),
                    StateMachineId = batch.StateMachineId,
                    Text = pending.Text
                }
            )
            .DistinctBy(entry => (entry.AggregateId, entry.TextHash))
            .ToList();

        await using var transaction = dbContext.Database.CurrentTransaction is null
            ? await dbContext.Database.BeginTransactionAsync(cancellationToken)
            : null;

        await dbContext.Set<PendingEmbeddingEntry>()
            .Where(
                entry => entry.ProjectorName == batch.ProjectorName
                    && aggregateIds.Contains(entry.AggregateId)
            )
            .ExecuteDeleteAsync(cancellationToken);
        dbContext.Set<PendingEmbeddingEntry>().AddRange(entries);
        await dbContext.SaveChangesAsync(cancellationToken);
        // ExecuteDelete bypasses the change tracker, so a tracked row would block writing it again.
        foreach (var entry in entries)
            dbContext.Entry(entry).State = EntityState.Detached;

        if (transaction is not null)
            await transaction.CommitAsync(cancellationToken);
    }

    public async Task<List<PendingEmbeddingOwner>> ReadOwners(CancellationToken cancellationToken)
    {
        var owners = await dbContext.Set<PendingEmbeddingEntry>()
            .AsNoTracking()
            .Select(entry => new { entry.ProjectorName, entry.StateMachineId, entry.AggregateId })
            .Distinct()
            .ToListAsync(cancellationToken);

        return owners
            .Select(
                owner => new PendingEmbeddingOwner(
                    owner.ProjectorName,
                    owner.StateMachineId,
                    AggregateId.FromDatabaseGuid(owner.AggregateId)
                )
            )
            .ToList();
    }

    public Task<List<string>> ReadTexts(
        PendingEmbeddingOwner owner,
        CancellationToken cancellationToken
    ) =>
        dbContext.Set<PendingEmbeddingEntry>()
            .AsNoTracking()
            .Where(
                entry => entry.ProjectorName == owner.ProjectorName
                    && entry.AggregateId == owner.AggregateId.Value
            )
            .Select(entry => entry.Text)
            .ToListAsync(cancellationToken);
}
