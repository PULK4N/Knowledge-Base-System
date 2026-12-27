namespace TaskModule.Application.DTOs;

public sealed record SequenceAgentDto(Guid SandboxId, Guid AgentId, string Prompt, bool IncludeEarlierResults);
