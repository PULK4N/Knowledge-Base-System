using TaskModule.Domain;

namespace TaskModule.Application.DTOs;

public sealed record TaskTreeDto(
    Guid TaskId,
    string Agent,
    bool IsCompleted,
    string? Response,
    Guid? MemoryId,
    List<AgentTaskNote> Notes,
    List<TaskTreeDto> Children
)
{
    public string Name { get; init; } = string.Empty;
    public int CurrentStepNumber { get; init; }
    public int StepNumber { get; init; }
}
