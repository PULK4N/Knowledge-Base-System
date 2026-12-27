namespace ScheduleModule.Domain;

public sealed record ScheduledScript(string RepositoryPath, string Shell, string Script, int TimeoutMinutes);
