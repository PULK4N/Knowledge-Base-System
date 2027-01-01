using System.Collections.Immutable;

namespace EmbeddingModule;

/// <summary>
/// Returns embeddings that are already cached and an empty one for every other text, so writing a
/// projection never waits for the model. <see cref="EmbeddingWorker"/> embeds the rest later.
/// </summary>
public sealed class StoredProjectionEmbeddingGenerator(
    IProjectionEmbeddingCache cache,
    EmbeddingOptions options
) : IProjectionEmbeddingGenerator
{
    public async Task<IReadOnlyList<ImmutableArray<float>>> Generate(
        IReadOnlyList<string> inputs,
        CancellationToken cancellationToken = default
    )
    {
        if (inputs.Count == 0)
            return [];

        var hashes = inputs
            .Select(input => EmbeddingTextHash.Create(options.Model, input))
            .ToList();
        var embeddings = await cache.Get(hashes.Distinct().ToList(), cancellationToken);

        return hashes
            .Select(
                hash => embeddings.TryGetValue(hash, out var embedding)
                    ? embedding
                    : ImmutableArray<float>.Empty
            )
            .ToList();
    }
}
