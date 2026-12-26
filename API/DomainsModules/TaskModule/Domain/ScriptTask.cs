using TaskModule.Shared;

namespace TaskModule.Domain;

public sealed record ScriptTask(TaskId Id, string RepositoryPath, string Shell, string Script);
