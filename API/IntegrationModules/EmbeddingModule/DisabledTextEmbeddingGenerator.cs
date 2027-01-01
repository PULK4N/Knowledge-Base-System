using System.Collections.Immutable;

namespace EmbeddingModule;

/// <summary>
/// Used when embeddings are turned off. Its empty embeddings make a search use keywords only.
/// </summary>
public sealed class DisabledTextEmbeddingGenerator : ITextEmbeddingGenerator
{
    public Task<IReadOnlyList<ImmutableArray<float>>> Generate(
        IReadOnlyList<string> inputs,
        CancellationToken cancellationToken = default
    ) =>
        Task.FromResult<IReadOnlyList<ImmutableArray<float>>>(
            inputs.Select(_ => ImmutableArray<float>.Empty).ToList()
        );
}
