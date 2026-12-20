using AgentTaskModule.Domain;

namespace AgentTaskModule.Application.DTOs;

public sealed record AgentTaskTreeDto(
    Guid TaskId,
    string Agent,
    bool IsCompleted,
    string? Response,
    Guid? MemoryId,
    List<AgentTaskNote> Notes,
    List<AgentTaskTreeDto> Children
);
