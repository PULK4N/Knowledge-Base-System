namespace TaskModule.Application.DTOs;

/// <summary>Everything in one step runs at the same time.</summary>
public sealed record SequenceStepDto(List<SequenceAgentDto> Agents, List<SequenceScriptDto> Scripts);
