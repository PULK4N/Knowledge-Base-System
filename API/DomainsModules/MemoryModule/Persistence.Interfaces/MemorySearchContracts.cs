using System.Collections.Immutable;
using EmbeddingModule;
using EventSourcing.Shared.Models;
using MemoryModule.Domain.Models;

namespace MemoryModule.Persistence.Interfaces;

public static class MemorySearchDocumentSources
{
    public const string ChatSummary = "chat_summary";
}

public sealed record MemorySearchDocument(
    AggregateId MemoryAggregateId,
    ThreadId ThreadId,
    PromptId PromptId,
    int HookIndex,
    int ChunkIndex,
    DateTime PromptStartTimestamp,
    string HookEventName,
    string? Model,
    string Text,
    ImmutableArray<float> Embedding
);

public sealed record MemorySearchCandidate(
    AggregateId MemoryAggregateId,
    ThreadId ThreadId,
    PromptId PromptId,
    int HookIndex,
    int ChunkIndex,
    DateTime PromptStartTimestamp,
    string HookEventName,
    string? Model,
    string Text
);

public sealed record MemorySearchResult(
    MemorySearchCandidate Memory,
    double Score,
    int? TextRank,
    int? VectorRank
);

/// <summary>
/// Hybrid search results split into the plain top matches and one best match
/// per memory session, so a single session cannot fill the whole result set
/// with its own chunks.
/// </summary>
public sealed record MemorySearchResults(
    IReadOnlyList<MemorySearchResult> TopMatches,
    IReadOnlyList<MemorySearchResult> DistinctSources
);

public sealed record MemorySearchProjectionBatch(
    List<AggregateId> MemoryAggregateIds,
    List<MemorySearchDocument> MemoryDocuments,
    List<KnowledgeSearchDocument> KnowledgeDocuments,
    PendingEmbeddingBatch PendingEmbeddings
);

public interface IMemorySearchProjectionWriter
{
    Task Write(
        MemorySearchProjectionBatch batch,
        CancellationToken cancellationToken = default
    );
}

/// <summary>
/// Limits a memory search to chunks whose time falls in the range. A prompt
/// chunk uses the prompt start time and a summary chunk the summary time. Both
/// bounds are inclusive UTC times; a missing bound leaves that side open.
/// </summary>
public sealed record MemorySearchTimeRange(DateTime? From, DateTime? To)
{
    public bool IsEmpty => From is null && To is null;
}

/// <summary>
/// Narrows the searched chunks before they are ranked. A model filter keeps
/// only prompt chunks recorded with that model, so summary chunks, which have
/// no model, are left out.
/// </summary>
public sealed record MemorySearchFilter(
    MemorySearchTimeRange? TimeRange = null,
    string? Model = null
)
{
    public bool IsEmpty =>
        (TimeRange is null || TimeRange.IsEmpty)
        && string.IsNullOrWhiteSpace(Model);
}

public sealed record HybridMemorySearchOptions
{
    public const int DefaultSourceResultCount = 10;
    public const int DefaultSourceCandidateCount = 200;

    public int ResultCount { get; init; } = 10;
    public int CandidateCount { get; init; } = 50;
    public int SourceResultCount { get; init; } = DefaultSourceResultCount;
    public int SourceCandidateCount { get; init; } = DefaultSourceCandidateCount;
    public double TextWeight { get; init; } = 1;
    public double VectorWeight { get; init; } = 1;
    public MemorySearchTimeRange? TimeRange { get; init; }
    public string? Model { get; init; }

    public MemorySearchFilter Filter => new(TimeRange, Model);
}

public interface IMemorySearchRepository
{
    Task Write(
        IReadOnlyCollection<AggregateId> memoryAggregateIds,
        IReadOnlyCollection<MemorySearchDocument> documents,
        CancellationToken cancellationToken = default
    );

    Task<IReadOnlyList<MemorySearchCandidate>> SearchText(
        List<string> keywords,
        KeywordMatch keywordMatch,
        int candidateCount,
        MemorySearchFilter? filter = null,
        CancellationToken cancellationToken = default
    );

    Task<IReadOnlyList<MemorySearchCandidate>> SearchVector(
        ImmutableArray<float> embedding,
        int candidateCount,
        MemorySearchFilter? filter = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Returns the best full-text match per memory session, scanning
    /// <paramref name="candidateCount"/> ranked rows and keeping at most
    /// <paramref name="sourceCount"/> distinct sessions.
    /// </summary>
    Task<IReadOnlyList<MemorySearchCandidate>> SearchTextBySource(
        List<string> keywords,
        KeywordMatch keywordMatch,
        int sourceCount,
        int candidateCount,
        MemorySearchFilter? filter = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Returns the best vector match per memory session, scanning
    /// <paramref name="candidateCount"/> nearest rows and keeping at most
    /// <paramref name="sourceCount"/> distinct sessions.
    /// </summary>
    Task<IReadOnlyList<MemorySearchCandidate>> SearchVectorBySource(
        ImmutableArray<float> embedding,
        int sourceCount,
        int candidateCount,
        MemorySearchFilter? filter = null,
        CancellationToken cancellationToken = default
    );
}

public interface IMemorySearch
{
    /// <param name="query">
    /// A meaningful sentence. Only the semantic vector leg reads it; when it is
    /// empty, the vector leg is skipped.
    /// </param>
    /// <param name="keywords">
    /// The words the full-text leg requires; a row matches when it contains
    /// all of them. When the list is empty, the text leg is skipped. At least
    /// one of the two inputs is required.
    /// </param>
    Task<IReadOnlyList<MemorySearchResult>> Search(
        string? query,
        List<string> keywords,
        HybridMemorySearchOptions? options = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Runs the ranked search and a second session-grouped search over the same
    /// index, so callers also receive matches from distinct memory sessions
    /// instead of repeated chunks of one session.
    /// </summary>
    Task<MemorySearchResults> SearchWithSources(
        string? query,
        List<string> keywords,
        HybridMemorySearchOptions? options = null,
        CancellationToken cancellationToken = default
    );
}
