using AgentTaskModule.Domain;

namespace AgentTaskModule.Application.DTOs;

public sealed record AgentTaskNotesDto(Guid TaskId, List<AgentTaskNote> Notes);
