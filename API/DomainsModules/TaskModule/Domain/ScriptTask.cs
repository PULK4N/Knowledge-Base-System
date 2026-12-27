using TaskModule.Shared;

namespace TaskModule.Domain;

public sealed class ScriptTask
{
    public required TaskId Id { get; init; }
    public required string RepositoryPath { get; init; }
    public required string Shell { get; init; }
    public required string Script { get; init; }
    public required int TimeoutMinutes { get; init; }
    public ScriptTaskStatus Status { get; set; }
    /// <summary>Meaningful only for a script that succeeded or failed; the other results have no exit code.</summary>
    public int ExitCode { get; set; }
    /// <summary>The last lines the script wrote, or why it could not start.</summary>
    public string Output { get; set; } = string.Empty;
}
