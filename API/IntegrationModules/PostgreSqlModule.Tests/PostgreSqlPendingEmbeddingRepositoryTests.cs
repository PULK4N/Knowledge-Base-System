using System.Collections.Immutable;
using EmbeddingModule;
using EventSourcing.Shared.Models;
using SkillsModule.Persistence.Interfaces;
using Xunit;

namespace PostgreSqlModule.Tests;

public sealed class PostgreSqlPendingEmbeddingRepositoryTests
{
    private const string Projector = "SkillSearchProjector";
    private const string StateMachine = "skills-state-machine";

    private static readonly EmbeddingOptions Options = new()
    {
        BaseUrl = new Uri("http://localhost")
    };

    private readonly AggregateId _first = AggregateId.FromDatabaseGuid(Guid.NewGuid());
    private readonly AggregateId _second = AggregateId.FromDatabaseGuid(Guid.NewGuid());

    [PostgreSqlFact]
    public async Task Replace_changes_only_the_written_aggregates_of_the_same_projector()
    {
        await using var database = await TemporaryPostgreSqlDatabase.Create();
        await using var dbContext = database.CreateDbContext();
        var repository = new PostgreSqlPendingEmbeddingRepository(dbContext, Options);
        await repository.Replace(Batch(Projector, _first, "old", "old"), CancellationToken.None);
        await repository.Replace(Batch(Projector, _second, "other skill"), CancellationToken.None);
        await repository.Replace(Batch("OtherProjector", _first, "other projector"), CancellationToken.None);

        await repository.Replace(Batch(Projector, _first, "new", "old"), CancellationToken.None);

        Assert.Equal(
            ["new", "old"],
            (await repository.ReadTexts(Owner(Projector, _first), CancellationToken.None)).Order()
        );
        Assert.Equal(3, (await repository.ReadOwners(CancellationToken.None)).Count);

        await repository.Replace(Batch(Projector, _first), CancellationToken.None);

        var owners = await repository.ReadOwners(CancellationToken.None);
        Assert.Equal(2, owners.Count);
        Assert.Contains(Owner(Projector, _second), owners);
        Assert.Contains(Owner("OtherProjector", _first), owners);
    }

    [PostgreSqlFact]
    public async Task Rows_without_an_embedding_are_found_by_text_but_not_by_vector()
    {
        await using var database = await TemporaryPostgreSqlDatabase.Create();
        await using var dbContext = database.CreateDbContext();
        var repository = new PostgreSqlSkillSearchRepository(dbContext);
        var embedding = Enumerable.Repeat(0.1f, 1024).ToImmutableArray();
        await repository.Write(
            [_first, _second],
            [
                new SkillSearchDocument(_first, "waiting", "SKILL.md", 0, "shared word", []),
                new SkillSearchDocument(_second, "embedded", "SKILL.md", 0, "shared word", embedding)
            ]
        );

        Assert.Equal(2, (await repository.SearchText(["shared"], 10)).Count);
        Assert.Equal(_second, Assert.Single(await repository.SearchVector(embedding, 10)).SkillAggregateId);
        Assert.Equal(
            _second,
            Assert.Single(await repository.SearchVectorBySource(embedding, 10, 10)).SkillAggregateId
        );
    }

    private static PendingEmbeddingBatch Batch(
        string projectorName,
        AggregateId aggregateId,
        params string[] texts
    ) =>
        new(
            projectorName,
            StateMachine,
            [aggregateId],
            texts.Select(text => new PendingEmbeddingText(aggregateId, text)).ToList()
        );

    private static PendingEmbeddingOwner Owner(string projectorName, AggregateId aggregateId) =>
        new(projectorName, StateMachine, aggregateId);
}
