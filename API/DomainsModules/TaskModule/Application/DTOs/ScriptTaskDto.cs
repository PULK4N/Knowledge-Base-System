using System.Text.Json.Serialization;
using TaskModule.Domain;

namespace TaskModule.Application.DTOs;

/// <summary><see cref="OutputFolder"/> is relative to the repository folder on the host.</summary>
public sealed record ScriptTaskDto(
    Guid TaskId,
    int StepNumber,
    string RepositoryPath,
    string Shell,
    string Script,
    int TimeoutMinutes,
    [property: JsonConverter(typeof(JsonStringEnumConverter<ScriptTaskStatus>))] ScriptTaskStatus Status,
    int ExitCode,
    string Output,
    string OutputFolder
);
