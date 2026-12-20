namespace MemoryModule.Application.DTOs;

public sealed record MemoryTaskRootDto(Guid RootTaskId, DateTime AssignedAt, bool Archived);
