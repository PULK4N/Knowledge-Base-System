namespace TaskModule.Application.DTOs;

public sealed record SequenceSummary(
    Guid Id, Guid ProjectId, string Name, int CurrentStepNumber, int StepCount, bool IsCompleted,
    DateTime CreatedAt, DateTime UpdatedAt);
