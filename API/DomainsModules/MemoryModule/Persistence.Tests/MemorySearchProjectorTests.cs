using System.Collections.Immutable;
using System.Text.Json;
using EmbeddingModule;
using EventSourcing.Shared.Models;
using MemoryModule.Domain;
using MemoryModule.Domain.Models;
using MemoryModule.Persistence.Interfaces;

namespace MemoryModule.Persistence.Tests;

public sealed class MemorySearchProjectorTests
{
    private static readonly AggregateId MemoryId =
        AggregateId.FromDatabaseGuid(
            Guid.Parse("11111111-1111-1111-1111-111111111111")
        );

    [Fact]
    public async Task Update_projects_each_hook_as_text_and_embedding()
    {
        var state = CreateMemory();
        var embeddingGenerator = new FakeEmbeddingGenerator();
        var repository = new FakeRepository();
        var knowledgeRepository = new FakeKnowledgeRepository();
        var projector = new MemorySearchProjector(
            embeddingGenerator,
            new FakeProjectionWriter(repository, knowledgeRepository)
        );

        await projector.Update([CreateStateInfo(state)]);

        var document = Assert.Single(repository.Documents);
        Assert.Equal(MemoryId, document.MemoryAggregateId);
        Assert.Equal("after_agent", document.HookEventName);
        Assert.Equal("claude-opus-5-5", document.Model);
        Assert.Contains("important memory", document.Text);
        Assert.Equal([1f, 2f], document.Embedding.ToArray());
        Assert.Equal([document.Text], embeddingGenerator.LastInputs);
        Assert.Equal(document.Embedding, Assert.Single(knowledgeRepository.Documents).Embedding);
    }

    [Fact]
    public async Task Update_leaves_commentary_out_of_search()
    {
        var state = CreateMemory();
        state.ChatPrompts.Values.Single().Commentaries =
            [new CommentaryRecord { ItemId = "item-2", Text = "progress note" }];
        var repository = new FakeRepository();
        var knowledgeRepository = new FakeKnowledgeRepository();
        var projector = new MemorySearchProjector(
            new FakeEmbeddingGenerator(),
            new FakeProjectionWriter(repository, knowledgeRepository)
        );

        await projector.Update([CreateStateInfo(state)]);

        var document = Assert.Single(repository.Documents);
        Assert.DoesNotContain("progress note", document.Text);
        Assert.DoesNotContain(
            knowledgeRepository.Documents,
            knowledge => knowledge.Text.Contains("progress note")
        );
    }

    [Fact]
    public async Task Update_projects_summary_as_searchable_text_and_embedding()
    {
        var state = CreateMemory();
        state.ChatSummary = new ChatSummary
        {
            Summary =
                "The chat established the event-sourcing architecture and its next steps.",
            SummaryTimestamp = new DateTime(
                2026,
                8,
                8,
                11,
                0,
                0,
                DateTimeKind.Utc
            )
        };
        state.ChatSummaries.Add(state.ChatSummary);
        var embeddingGenerator = new FakeEmbeddingGenerator();
        var repository = new FakeRepository();
        var knowledgeRepository = new FakeKnowledgeRepository();
        var projector = new MemorySearchProjector(
            embeddingGenerator,
            new FakeProjectionWriter(repository, knowledgeRepository)
        );

        await projector.Update([CreateStateInfo(state)]);

        Assert.Equal(2, repository.Documents.Count);
        var document = repository.Documents.Single(
            document =>
                document.HookEventName
                == MemorySearchDocumentSources.ChatSummary
        );
        Assert.Equal(MemoryId, document.MemoryAggregateId);
        Assert.Equal(Guid.Empty, document.PromptId.Value);
        Assert.Null(document.Model);
        Assert.Equal(
            state.ChatSummary.SummaryTimestamp,
            document.PromptStartTimestamp
        );
        Assert.Contains(state.ChatSummary.Summary, document.Text);
        Assert.Equal([1f, 2f], document.Embedding.ToArray());
        Assert.Contains(document.Text, embeddingGenerator.LastInputs);
    }

    [Fact]
    public async Task Update_projects_every_summary_with_its_own_source_key()
    {
        var state = CreateMemory();
        var firstTimestamp = new DateTime(2026, 8, 8, 11, 0, 0, DateTimeKind.Utc);
        var secondTimestamp = firstTimestamp.AddHours(1);
        state.ChatSummaries.Add(
            new ChatSummary { Summary = "Older summary", SummaryTimestamp = firstTimestamp }
        );
        state.ChatSummaries.Add(
            new ChatSummary { Summary = " ", SummaryTimestamp = firstTimestamp }
        );
        state.ChatSummaries.Add(
            new ChatSummary { Summary = "Latest summary", SummaryTimestamp = secondTimestamp }
        );
        var repository = new FakeRepository();
        var knowledgeRepository = new FakeKnowledgeRepository();
        var projector = new MemorySearchProjector(
            new FakeEmbeddingGenerator(),
            new FakeProjectionWriter(repository, knowledgeRepository)
        );

        await projector.Update([CreateStateInfo(state)]);

        var summaries = repository.Documents
            .Where(document => document.HookEventName == MemorySearchDocumentSources.ChatSummary)
            .OrderBy(document => document.HookIndex)
            .ToList();
        Assert.Equal([0, 2], summaries.Select(document => document.HookIndex).ToList());
        Assert.Contains("Older summary", summaries[0].Text);
        Assert.Equal(firstTimestamp, summaries[0].PromptStartTimestamp);
        Assert.Contains("Latest summary", summaries[1].Text);
        Assert.Equal(secondTimestamp, summaries[1].PromptStartTimestamp);
        Assert.Equal(
            ["summary:0", "summary:2"],
            knowledgeRepository.Documents
                .Where(document => document.SourceType == KnowledgeSearchSourceTypes.MemorySummary)
                .Select(document => document.SourceKey)
                .Order(StringComparer.Ordinal)
                .ToList()
        );
    }

    [Fact]
    public async Task Update_replaces_deleted_memory_with_empty_snapshot()
    {
        var state = CreateMemory();
        state.IsDeleted = true;
        var repository = new FakeRepository();
        var knowledgeRepository = new FakeKnowledgeRepository();
        var projector = new MemorySearchProjector(
            new FakeEmbeddingGenerator(),
            new FakeProjectionWriter(repository, knowledgeRepository)
        );

        await projector.Update([CreateStateInfo(state)]);

        Assert.Equal([MemoryId], repository.AggregateIds);
        Assert.Empty(repository.Documents);
        Assert.Equal([MemoryId], knowledgeRepository.OwnerAggregateIds);
        Assert.Empty(knowledgeRepository.Documents);
    }

    [Theory]
    [InlineData(
        """{"hook_event_name":"UserPromptSubmit","prompt":"Remember the outbox","session_id":"019f"}""",
        "Remember the outbox"
    )]
    [InlineData(
        """{"hook_event_name":"Stop","last_assistant_message":"Requeued the payload."}""",
        "Requeued the payload."
    )]
    public void CompileChunks_embeds_only_the_conversation_text(
        string payloadJson,
        string expectedText
    )
    {
        var prompt = CreateMemory().ChatPrompts.Values.Single();
        var hook = prompt.PromptHookRecords.Single();
        hook.Payload = JsonDocument.Parse(payloadJson).RootElement;

        var text = Assert.Single(
            MemoryTextChunker.CompileChunks(prompt, hook)
        );

        Assert.Contains(expectedText, text);
        Assert.DoesNotContain("session_id", text);
        Assert.DoesNotContain("Payload:", text);
    }

    [Fact]
    public void CompileChunks_falls_back_to_the_whole_payload()
    {
        var prompt = CreateMemory().ChatPrompts.Values.Single();
        var hook = prompt.PromptHookRecords.Single();
        hook.Payload = JsonSerializer.SerializeToElement(
            new { session_id = "019f", note = "no message property" }
        );

        var text = Assert.Single(
            MemoryTextChunker.CompileChunks(prompt, hook)
        );

        Assert.Contains("Payload:", text);
        Assert.Contains("session_id", text);
        Assert.Contains("no message property", text);
    }

    [Fact]
    public void CompileChunks_uses_overlapping_bounded_chunks()
    {
        var prompt = CreateMemory().ChatPrompts.Values.Single();
        var hook = prompt.PromptHookRecords.Single();
        hook.Payload = JsonSerializer.SerializeToElement(
            new { value = new string('x', 4000) }
        );

        var chunks = MemoryTextChunker.CompileChunks(prompt, hook);

        Assert.True(chunks.Count > 1);
        Assert.All(
            chunks,
            chunk => Assert.InRange(
                chunk.Length,
                1,
                MemoryTextChunker.MaximumChunkLength
            )
        );
        Assert.Equal(
            chunks[0][^MemoryTextChunker.ChunkOverlapLength..],
            chunks[1][..MemoryTextChunker.ChunkOverlapLength]
        );
    }

    private static MemoryStateData CreateMemory()
    {
        var promptId = new PromptId(
            Guid.Parse("22222222-2222-2222-2222-222222222222")
        );
        var state = new MemoryStateData(MemoryId)
        {
            ThreadId = new ThreadId(
                Guid.Parse("33333333-3333-3333-3333-333333333333")
            )
        };
        state.ChatPrompts.Add(
            promptId,
            new ChatPrompt
            {
                PromptId = promptId,
                Model = " claude-opus-5-5 ",
                PromptStartTimestamp = new DateTime(
                    2026,
                    8,
                    8,
                    10,
                    0,
                    0,
                    DateTimeKind.Utc
                ),
                PromptHookRecords =
                [
                    new PromptHookRecord
                    {
                        HookEventName = "after_agent",
                        Payload = JsonSerializer.SerializeToElement(
                            new { value = "important memory" }
                        )
                    }
                ]
            }
        );

        return state;
    }

    private static StateInfo CreateStateInfo(MemoryStateData state) =>
        StateInfo.Create(state, "memory-state-machine", state.Id);

    private sealed class FakeEmbeddingGenerator : IProjectionEmbeddingGenerator
    {
        public IReadOnlyList<string> LastInputs { get; private set; } = [];

        public Task<IReadOnlyList<ImmutableArray<float>>> Generate(
            IReadOnlyList<string> inputs,
            CancellationToken cancellationToken = default
        )
        {
            LastInputs = inputs;
            return Task.FromResult<IReadOnlyList<ImmutableArray<float>>>(
                inputs
                    .Select(_ => ImmutableArray.Create(1f, 2f))
                    .ToList()
            );
        }
    }

    private sealed class FakeRepository : IMemorySearchRepository
    {
        public IReadOnlyCollection<AggregateId> AggregateIds { get; private set; } = [];
        public IReadOnlyCollection<MemorySearchDocument> Documents { get; private set; } = [];

        public Task Write(
            IReadOnlyCollection<AggregateId> memoryAggregateIds,
            IReadOnlyCollection<MemorySearchDocument> documents,
            CancellationToken cancellationToken = default
        )
        {
            AggregateIds = memoryAggregateIds;
            Documents = documents;
            return Task.CompletedTask;
        }

        public Task<IReadOnlyList<MemorySearchCandidate>> SearchText(
            List<string> keywords,
            KeywordMatch keywordMatch,
            int candidateCount,
            MemorySearchFilter? filter = null,
            CancellationToken cancellationToken = default
        ) => throw new NotSupportedException();

        public Task<IReadOnlyList<MemorySearchCandidate>> SearchVector(
            ImmutableArray<float> embedding,
            int candidateCount,
            MemorySearchFilter? filter = null,
            CancellationToken cancellationToken = default
        ) => throw new NotSupportedException();

        public Task<IReadOnlyList<MemorySearchCandidate>> SearchTextBySource(
            List<string> keywords,
            KeywordMatch keywordMatch,
            int sourceCount,
            int candidateCount,
            MemorySearchFilter? filter = null,
            CancellationToken cancellationToken = default
        ) => throw new NotSupportedException();

        public Task<IReadOnlyList<MemorySearchCandidate>> SearchVectorBySource(
            ImmutableArray<float> embedding,
            int sourceCount,
            int candidateCount,
            MemorySearchFilter? filter = null,
            CancellationToken cancellationToken = default
        ) => throw new NotSupportedException();
    }

    private sealed class FakeKnowledgeRepository : IKnowledgeSearchRepository
    {
        public List<KnowledgeSearchDocument> Documents { get; private set; } = [];
        public List<AggregateId> OwnerAggregateIds { get; private set; } = [];

        public Task Write(string ownerType, List<AggregateId> ownerAggregateIds, List<KnowledgeSearchDocument> documents, CancellationToken cancellationToken = default)
        {
            OwnerAggregateIds = ownerAggregateIds;
            Documents = documents;
            return Task.CompletedTask;
        }

        public Task<List<KnowledgeSearchCandidate>> SearchText(List<string> keywords, KeywordMatch keywordMatch, int candidateCount, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<List<KnowledgeSearchCandidate>> SearchVector(ImmutableArray<float> embedding, int candidateCount, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<List<KnowledgeSearchCandidate>> SearchTextBySource(List<string> keywords, KeywordMatch keywordMatch, int sourceCount, int candidateCount, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<List<KnowledgeSearchCandidate>> SearchVectorBySource(ImmutableArray<float> embedding, int sourceCount, int candidateCount, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }

    private sealed class FakeProjectionWriter(
        FakeRepository repository,
        FakeKnowledgeRepository knowledgeRepository
    ) : IMemorySearchProjectionWriter
    {
        public async Task Write(
            MemorySearchProjectionBatch batch,
            CancellationToken cancellationToken = default
        )
        {
            await repository.Write(
                batch.MemoryAggregateIds,
                batch.MemoryDocuments,
                cancellationToken
            );
            await knowledgeRepository.Write(
                KnowledgeSearchOwnerTypes.Memory,
                batch.MemoryAggregateIds,
                batch.KnowledgeDocuments,
                cancellationToken
            );
        }
    }
}
