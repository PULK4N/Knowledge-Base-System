using System.Text.Json;
using EmbeddingModule;
using EventSourcing.Shared.Models;
using FeatureModule.Persistence.Interfaces;
using MemoryModule.Domain.Models;
using MemoryModule.Persistence.Interfaces;
using SkillsModule.Persistence.Interfaces;
using Xunit;

namespace PostgreSqlModule.Tests;

public sealed class PostgreSqlKeywordSearchTests
{
    [PostgreSqlFact]
    public async Task Any_match_puts_texts_with_more_keywords_first_and_ignores_operators()
    {
        await using var database = await TemporaryPostgreSqlDatabase.Create();
        await using var dbContext = database.CreateDbContext();
        var repository = new PostgreSqlSkillSearchRepository(dbContext);
        var documents = new List<SkillSearchDocument>
        {
            Skill("one", "outbox outbox outbox outbox"),
            Skill("two", "outbox retry"),
            Skill("three", "outbox retry broker"),
            Skill("none", "unrelated")
        };
        await repository.Write(documents.Select(document => document.SkillAggregateId).ToList(), documents);
        List<string> keywords = ["outbox", "retry", "broker", "!!!", "it's | & bad:*"];

        var any = await repository.SearchText(keywords, KeywordMatch.Any, 10);
        var anyBySource = await repository.SearchTextBySource(keywords, KeywordMatch.Any, 10, 10);
        var all = await repository.SearchText(["outbox", "retry"], KeywordMatch.All, 10);

        Assert.Equal(["three", "two", "one"], any.Select(candidate => candidate.SkillName));
        Assert.Equal(["three", "two", "one"], anyBySource.Select(candidate => candidate.SkillName));
        Assert.Equal(["three", "two"], all.Select(candidate => candidate.SkillName).Order());
        Assert.Empty(await repository.SearchText(["!!!"], KeywordMatch.Any, 10));
    }

    [PostgreSqlFact]
    public async Task Any_match_keeps_the_memory_filter()
    {
        await using var database = await TemporaryPostgreSqlDatabase.Create();
        await using var dbContext = database.CreateDbContext();
        var repository = new PostgreSqlMemorySearchRepository(dbContext);
        var documents = new List<MemorySearchDocument>
        {
            Memory("first-model", "outbox retry"),
            Memory("second-model", "outbox")
        };
        await repository.Write(documents.Select(document => document.MemoryAggregateId).ToList(), documents);
        var filter = new MemorySearchFilter(null, "second-model");

        var matches = await repository.SearchText(["outbox", "retry"], KeywordMatch.Any, 10, filter);
        var sources = await repository.SearchTextBySource(["outbox", "retry"], KeywordMatch.Any, 10, 10, filter);

        Assert.Equal(documents[1].MemoryAggregateId, Assert.Single(matches).MemoryAggregateId);
        Assert.Equal(documents[1].MemoryAggregateId, Assert.Single(sources).MemoryAggregateId);
    }

    [PostgreSqlFact]
    public async Task Any_match_works_for_feature_records_and_the_global_search()
    {
        await using var database = await TemporaryPostgreSqlDatabase.Create();
        await using var dbContext = database.CreateDbContext();
        var less = AggregateId.FromDatabaseGuid(Guid.NewGuid());
        var more = AggregateId.FromDatabaseGuid(Guid.NewGuid());
        var records = new PostgreSqlFeatureRecordSearchRepository(dbContext);
        var knowledge = new PostgreSqlKnowledgeSearchRepository(dbContext);
        await records.Write([less, more], [Record(less, "outbox"), Record(more, "outbox retry")]);
        await knowledge.Write(
            KnowledgeSearchOwnerTypes.Feature,
            [less, more],
            [Knowledge(less, "outbox"), Knowledge(more, "outbox retry")]
        );
        List<string> keywords = ["outbox", "retry", "missing"];

        Assert.Equal(
            [more, less],
            (await records.SearchText(keywords, KeywordMatch.Any, 10)).Select(match => match.FeatureAggregateId));
        Assert.Equal(
            [more, less],
            (await records.SearchTextBySource(keywords, KeywordMatch.Any, 10, 10))
                .Select(match => match.FeatureAggregateId));
        Assert.Equal(
            [more, less],
            (await knowledge.SearchText(keywords, KeywordMatch.Any, 10)).Select(match => match.OwnerAggregateId));
        Assert.Equal(
            [more, less],
            (await knowledge.SearchTextBySource(keywords, KeywordMatch.Any, 10, 10))
                .Select(match => match.OwnerAggregateId));
    }

    private static FeatureRecordSearchDocument Record(AggregateId featureId, string text) =>
        new(featureId, "feature", Guid.NewGuid(), "research", "title", "", "", DateTime.UnixEpoch, 0, text, []);

    private static KnowledgeSearchDocument Knowledge(AggregateId featureId, string text) =>
        new(
            KnowledgeSearchOwnerTypes.Feature,
            featureId,
            KnowledgeSearchSourceTypes.Feature,
            "overview",
            0,
            DateTime.UnixEpoch,
            JsonSerializer.SerializeToElement(new { }),
            "",
            text,
            []
        );

    private static SkillSearchDocument Skill(string name, string text) =>
        new(AggregateId.FromDatabaseGuid(Guid.NewGuid()), name, "SKILL.md", 0, text, []);

    private static MemorySearchDocument Memory(string model, string text) =>
        new(
            AggregateId.FromDatabaseGuid(Guid.NewGuid()),
            new ThreadId(Guid.NewGuid()),
            new PromptId(Guid.NewGuid()),
            0,
            0,
            DateTime.UnixEpoch,
            "UserPromptSubmit",
            model,
            text,
            []
        );
}
