using SandboxModule.Domain;

namespace SandboxModule.Application.DTOs;

public sealed record TaskNotesDto(Guid TaskId, List<TaskNote> Notes);
