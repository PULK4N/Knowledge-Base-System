using System.Collections.Immutable;
using EmbeddingModule;
using EventSourcing.Persistence;
using EventSourcing.Shared.Models;
using Microsoft.EntityFrameworkCore;
using Pgvector;
using Pgvector.EntityFrameworkCore;
using SkillsModule.Persistence.Interfaces;

namespace PostgreSqlModule;

internal sealed class PostgreSqlSkillSearchRepository(
    EventSourcingDbContext dbContext
) : ISkillSearchRepository
{
    private const string Table = "SkillSearchEntries";
    private const string SourceColumns = "\"SkillAggregateId\"";
    private const string TieBreakers = "\"SkillName\", \"SourcePath\", \"ChunkIndex\"";

    public async Task Write(
        IReadOnlyCollection<AggregateId> skillAggregateIds,
        IReadOnlyCollection<SkillSearchDocument> documents,
        CancellationToken cancellationToken = default
    )
    {
        var aggregateIds = skillAggregateIds
            .Select(aggregateId => aggregateId.Value)
            .Distinct()
            .ToList();

        if (aggregateIds.Count == 0)
            return;

        await using var transaction = dbContext.Database.CurrentTransaction is null
            ? await dbContext.Database.BeginTransactionAsync(cancellationToken)
            : null;

        await dbContext.Set<SkillSearchEntry>()
            .Where(entry => aggregateIds.Contains(entry.SkillAggregateId))
            .ExecuteDeleteAsync(cancellationToken);

        await dbContext.Set<SkillSearchEntry>().AddRangeAsync(
            documents.Select(ToEntry),
            cancellationToken
        );
        await dbContext.SaveChangesAsync(cancellationToken);

        if (transaction is not null)
            await transaction.CommitAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<SkillSearchCandidate>> SearchText(
        List<string> keywords,
        KeywordMatch keywordMatch,
        int candidateCount,
        CancellationToken cancellationToken = default
    )
    {
        var query = keywordMatch == KeywordMatch.All
            ? CreateTextQuery(keywords, candidateCount)
            : CreateAnyKeywordQuery(keywords, candidateCount);
        var entries = await query.ToListAsync(cancellationToken);

        return entries.Select(ToCandidate).ToList();
    }

    private IQueryable<SkillSearchEntry> CreateAnyKeywordQuery(
        List<string> keywords,
        int candidateCount
    ) =>
        dbContext.Set<SkillSearchEntry>()
            .FromSqlRaw(
                SourceSearchSql.TextCandidates(
                    Table,
                    TieBreakers,
                    KeywordMatch.Any
                ),
                SourceSearchSql.TextParameters(keywords, candidateCount, candidateCount)
            )
            .AsNoTracking();

    internal IQueryable<SkillSearchEntry> CreateTextQuery(
        List<string> keywords,
        int candidateCount
    ) =>
        dbContext.Set<SkillSearchEntry>()
            .AsNoTracking()
            .Where(
                entry => entry.SearchVector.Matches(
                    EF.Functions.PlainToTsQuery(
                        "simple",
                        SearchKeywordLimits.ToTextQuery(keywords)
                    )
                )
            )
            .OrderByDescending(
                entry => entry.SearchVector.RankCoverDensity(
                    EF.Functions.PlainToTsQuery(
                        "simple",
                        SearchKeywordLimits.ToTextQuery(keywords)
                    )
                )
            )
            .ThenBy(entry => entry.SkillName)
            .ThenBy(entry => entry.SourcePath)
            .ThenBy(entry => entry.ChunkIndex)
            .Take(candidateCount);

    public async Task<IReadOnlyList<SkillSearchCandidate>> SearchVector(
        ImmutableArray<float> embedding,
        int candidateCount,
        CancellationToken cancellationToken = default
    )
    {
        var entries = await CreateVectorQuery(embedding, candidateCount)
            .ToListAsync(cancellationToken);

        return entries.Select(ToCandidate).ToList();
    }

    internal IQueryable<SkillSearchEntry> CreateVectorQuery(
        ImmutableArray<float> embedding,
        int candidateCount
    )
    {
        var vector = new Vector(embedding.ToArray());

        return dbContext.Set<SkillSearchEntry>()
            .AsNoTracking()
            .Where(entry => entry.Embedding != null)
            .OrderBy(entry => entry.Embedding!.CosineDistance(vector))
            .ThenBy(entry => entry.SkillName)
            .ThenBy(entry => entry.SourcePath)
            .ThenBy(entry => entry.ChunkIndex)
            .Take(candidateCount);
    }

    public async Task<IReadOnlyList<SkillSearchCandidate>> SearchTextBySource(
        List<string> keywords,
        KeywordMatch keywordMatch,
        int sourceCount,
        int candidateCount,
        CancellationToken cancellationToken = default
    )
    {
        var entries = await CreateTextSourceQuery(
            keywords,
            keywordMatch,
            sourceCount,
            candidateCount
        ).ToListAsync(cancellationToken);

        return entries.Select(ToCandidate).ToList();
    }

    internal IQueryable<SkillSearchEntry> CreateTextSourceQuery(
        List<string> keywords,
        KeywordMatch keywordMatch,
        int sourceCount,
        int candidateCount
    ) =>
        dbContext.Set<SkillSearchEntry>()
            .FromSqlRaw(
                SourceSearchSql.Text(Table, SourceColumns, TieBreakers, keywordMatch),
                SourceSearchSql.TextParameters(
                    keywords,
                    sourceCount,
                    candidateCount
                )
            )
            .AsNoTracking();

    public async Task<IReadOnlyList<SkillSearchCandidate>> SearchVectorBySource(
        ImmutableArray<float> embedding,
        int sourceCount,
        int candidateCount,
        CancellationToken cancellationToken = default
    )
    {
        var entries = await CreateVectorSourceQuery(
            embedding,
            sourceCount,
            candidateCount
        ).ToListAsync(cancellationToken);

        return entries.Select(ToCandidate).ToList();
    }

    internal IQueryable<SkillSearchEntry> CreateVectorSourceQuery(
        ImmutableArray<float> embedding,
        int sourceCount,
        int candidateCount
    ) =>
        dbContext.Set<SkillSearchEntry>()
            .FromSqlRaw(
                SourceSearchSql.Vector(Table, SourceColumns, TieBreakers),
                SourceSearchSql.VectorParameters(
                    embedding,
                    sourceCount,
                    candidateCount
                )
            )
            .AsNoTracking();

    private static SkillSearchEntry ToEntry(
        SkillSearchDocument document
    ) =>
        new()
        {
            SkillAggregateId = document.SkillAggregateId.Value,
            SkillName = document.SkillName,
            SourcePath = document.SourcePath,
            ChunkIndex = document.ChunkIndex,
            Text = document.Text,
            Embedding = EmbeddingVector.From(document.Embedding)
        };

    private static SkillSearchCandidate ToCandidate(
        SkillSearchEntry entry
    ) =>
        new(
            AggregateId.FromDatabaseGuid(entry.SkillAggregateId),
            entry.SkillName,
            entry.SourcePath,
            entry.ChunkIndex,
            entry.Text
        );
}
