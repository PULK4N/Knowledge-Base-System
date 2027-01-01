using NpgsqlTypes;
using Pgvector;

namespace PostgreSqlModule;

internal sealed class SkillSearchEntry
{
    public Guid SkillAggregateId { get; set; }
    public required string SkillName { get; set; }
    public required string SourcePath { get; set; }
    public int ChunkIndex { get; set; }
    public required string Text { get; set; }
    /// <summary>Null while the text waits for the next embedding run.</summary>
    public Vector? Embedding { get; set; }
    public NpgsqlTsVector SearchVector { get; set; } = null!;
}
