namespace SandboxModule.Application.DTOs;

public sealed record TaskRowDto(Guid TaskId, Guid? ParentTaskId, int Depth, string Agent, string Status,
    Guid? MemoryId, int NoteCount);
