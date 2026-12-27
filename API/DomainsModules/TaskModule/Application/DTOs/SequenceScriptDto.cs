namespace TaskModule.Application.DTOs;

public sealed record SequenceScriptDto(string RepositoryPath, string Shell, string Script, int TimeoutMinutes);
