using TaskModule.Shared;

namespace TaskModule.Domain;

/// <summary>A script the host runner runs in one of the project's repository folders.</summary>
public sealed record ScriptTaskDefinition(
    TaskId Id, string RepositoryPath, string Shell, string Script, int TimeoutMinutes);
