using TaskModule.Application.DTOs;

namespace TaskModule.API.Requests;

public sealed record StartAgentSequenceRequest(Guid ProjectId, List<SequenceStepDto> Steps);
