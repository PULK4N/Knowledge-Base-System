namespace SandboxModule.Application.DTOs;

public sealed record TaskTreeDto(List<TaskRowDto> Rows, bool Truncated);
