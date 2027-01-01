namespace PostgreSqlModule;

internal sealed class PendingEmbeddingEntry
{
    public required string ProjectorName { get; set; }
    public Guid AggregateId { get; set; }
    public required string TextHash { get; set; }
    public required string StateMachineId { get; set; }
    public required string Text { get; set; }
}
