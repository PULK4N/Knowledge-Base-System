namespace ProjectModule.Application.DTOs;

/// <summary>The model and reasoning a sandbox agent runs on; empty values mean the sandbox default.</summary>
public sealed record AgentModelDto(string Model, string Reasoning);
