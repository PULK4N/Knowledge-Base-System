using System.Collections.Immutable;
using EmbeddingModule;
using MemoryModule.Persistence.Interfaces;

namespace MemoryModule.Persistence;

public sealed class MemorySearch(
    ITextEmbeddingGenerator embeddingGenerator,
    IMemorySearchRepository repository
) : IMemorySearch
{
    private static readonly IReadOnlyList<MemorySearchCandidate> NoCandidates =
        [];

    public async Task<IReadOnlyList<MemorySearchResult>> Search(
        string? query,
        List<string> keywords,
        HybridMemorySearchOptions? options = null,
        CancellationToken cancellationToken = default
    )
    {
        options = Prepare(query, keywords, options);
        var filter = options.Filter;

        var embedding = await Embed(query, cancellationToken);
        var keywordMatch = MatchFor(embedding);
        keywords = KeywordsFor(query, keywords, embedding);

        var textCandidates = keywords.Count == 0
            ? NoCandidates
            : await repository.SearchText(
                keywords,
                keywordMatch,
                options.CandidateCount,
                filter,
                cancellationToken
            );
        var vectorCandidates = embedding is { IsEmpty: false } queryEmbedding
            ? await repository.SearchVector(
                queryEmbedding,
                options.CandidateCount,
                filter,
                cancellationToken
            )
            : NoCandidates;

        return HybridMemoryRanker.Fuse(
            textCandidates,
            vectorCandidates,
            options
        );
    }

    public async Task<MemorySearchResults> SearchWithSources(
        string? query,
        List<string> keywords,
        HybridMemorySearchOptions? options = null,
        CancellationToken cancellationToken = default
    )
    {
        options = Prepare(query, keywords, options);
        var filter = options.Filter;

        var embedding = await Embed(query, cancellationToken);
        var keywordMatch = MatchFor(embedding);
        keywords = KeywordsFor(query, keywords, embedding);

        var textCandidates = NoCandidates;
        var textSourceCandidates = NoCandidates;
        if (keywords.Count > 0)
        {
            textCandidates = await repository.SearchText(
                keywords,
                keywordMatch,
                options.CandidateCount,
                filter,
                cancellationToken
            );
            textSourceCandidates = await repository.SearchTextBySource(
                keywords,
                keywordMatch,
                options.SourceResultCount,
                options.SourceCandidateCount,
                filter,
                cancellationToken
            );
        }

        var vectorCandidates = NoCandidates;
        var vectorSourceCandidates = NoCandidates;
        if (embedding is { IsEmpty: false } queryEmbedding)
        {
            vectorCandidates = await repository.SearchVector(
                queryEmbedding,
                options.CandidateCount,
                filter,
                cancellationToken
            );
            vectorSourceCandidates = await repository.SearchVectorBySource(
                queryEmbedding,
                options.SourceResultCount,
                options.SourceCandidateCount,
                filter,
                cancellationToken
            );
        }

        return new MemorySearchResults(
            HybridMemoryRanker.Fuse(
                textCandidates,
                vectorCandidates,
                options
            ),
            HybridMemoryRanker.FuseSources(
                textSourceCandidates,
                vectorSourceCandidates,
                options
            )
        );
    }

    private async Task<ImmutableArray<float>?> Embed(
        string? query,
        CancellationToken cancellationToken
    ) =>
        string.IsNullOrWhiteSpace(query)
            ? null
            : (await embeddingGenerator.Generate(
                [query],
                cancellationToken
            )).Single();

    /// <summary>An empty embedding means embeddings are turned off.</summary>
    private static KeywordMatch MatchFor(ImmutableArray<float>? embedding) =>
        embedding is { IsEmpty: true } ? KeywordMatch.Any : KeywordMatch.All;

    /// <summary>
    /// A search that has only a sentence still finds something without embeddings, because the
    /// words of the sentence then serve as keywords.
    /// </summary>
    private static List<string> KeywordsFor(
        string? query,
        List<string> keywords,
        ImmutableArray<float>? embedding
    ) =>
        keywords.Count == 0 && embedding is { IsEmpty: true }
            ? SearchKeywordLimits.FromText(query!)
            : keywords;

    private static HybridMemorySearchOptions Prepare(
        string? query,
        List<string> keywords,
        HybridMemorySearchOptions? options
    )
    {
        if (string.IsNullOrWhiteSpace(query) && keywords.Count == 0)
        {
            throw new ArgumentException(
                "A search query or search keywords are required.",
                nameof(query)
            );
        }

        if (keywords.Count > 0 && !SearchKeywordLimits.AreValid(keywords))
        {
            throw new ArgumentException(
                $"Search keywords must contain between {SearchKeywordLimits.MinimumCount} and {SearchKeywordLimits.MaximumCount} non-empty words.",
                nameof(keywords)
            );
        }

        options ??= new HybridMemorySearchOptions();
        HybridMemoryRanker.Validate(options);

        return options;
    }
}
