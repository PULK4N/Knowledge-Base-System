using TaskModule.Domain;

namespace TaskModule.Application.DTOs;

/// <summary>
/// <see cref="IsFailed"/> means the sequence ended because a script did not succeed; <see cref="IsCompleted"/> is
/// then also true. Only a sequence itself has a name, a current step and scripts.
/// </summary>
public sealed record TaskTreeDto(
    Guid TaskId,
    string Name,
    string Agent,
    int StepNumber,
    int CurrentStepNumber,
    bool IsCompleted,
    bool IsFailed,
    string? Response,
    Guid? MemoryId,
    List<AgentTaskNote> Notes,
    List<TaskTreeDto> Children,
    List<ScriptTaskDto> Scripts
);
