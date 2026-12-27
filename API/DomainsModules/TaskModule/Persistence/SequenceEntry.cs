namespace TaskModule.Persistence;

public sealed class SequenceEntry
{
    public Guid Id { get; init; }
    public Guid ProjectId { get; init; }
    public string Name { get; init; } = string.Empty;
    public int CurrentStepNumber { get; init; }
    public int StepCount { get; init; }
    /// <summary>The sequence has ended, successfully or not.</summary>
    public bool IsCompleted { get; init; }
    public bool IsFailed { get; init; }
    public DateTime CreatedAt { get; init; }
    public DateTime UpdatedAt { get; init; }
    public long ProjectedOrderNumber { get; init; }
}
