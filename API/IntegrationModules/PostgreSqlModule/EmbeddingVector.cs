using System.Collections.Immutable;
using Pgvector;

namespace PostgreSqlModule;

internal static class EmbeddingVector
{
    /// <summary>Stores an empty embedding, which means "not calculated yet", as null.</summary>
    public static Vector? From(ImmutableArray<float> embedding) =>
        embedding.IsEmpty ? null : new Vector(embedding.ToArray());
}
