namespace ScheduleModule.Domain.Validators;

/// <summary>Checks shared by the schedule validators. Each returns the reason to refuse an event, or null.</summary>
internal static class ScheduleRules
{
    /// <summary>Refuses unknown and ended schedules, and changes based on an older revision.</summary>
    public static string? ChangeProblem(ScheduledJob? scheduledJob, uint expectedRevision) => scheduledJob switch
    {
        null => "Unknown schedule.",
        { Status: ScheduleStatus.Finished or ScheduleStatus.Cancelled } => "This schedule has ended.",
        _ when scheduledJob.Revision != expectedRevision => "The schedule changed. Refresh and try again.",
        _ => null
    };

    public static string? DefinitionProblem(ScheduleDefinition definition, DateTimeOffset nextRun)
    {
        if (string.IsNullOrWhiteSpace(definition.Name) || definition.ProjectId == default)
            return "Give the schedule a name and select a project.";
        if (nextRun == default || string.IsNullOrWhiteSpace(definition.TimeZone))
            return "A schedule needs a due time and time zone.";
        return definition.Steps.IsDefaultOrEmpty || definition.Steps.Any(InvalidStep)
            ? "Each step needs an agent with a sandbox and prompt, or a script with a folder, shell and time limit."
            : null;
    }

    /// <summary>An automatic run must take the exact due time, and a repeating schedule must then move forward.</summary>
    public static string? DueProblem(
        ScheduledJob scheduledJob, DateTimeOffset dueAt, DateTimeOffset processedAt, DateTimeOffset nextRun)
    {
        if (scheduledJob.Status != ScheduleStatus.Enabled || scheduledJob.NextRun != dueAt || dueAt > processedAt)
            return "This schedule is not due.";
        return scheduledJob.Definition.Cron.Length > 0 && nextRun <= processedAt
            ? "Advance the schedule past the current time."
            : null;
    }

    private static bool InvalidStep(ScheduledStep scheduledStep) =>
        scheduledStep.Agents.IsDefault || scheduledStep.Scripts.IsDefault ||
        (scheduledStep.Agents.IsEmpty && scheduledStep.Scripts.IsEmpty) ||
        scheduledStep.Agents.Any(scheduledAgent =>
            scheduledAgent.SandboxId == default || scheduledAgent.AgentId == default ||
            string.IsNullOrWhiteSpace(scheduledAgent.Prompt)) ||
        scheduledStep.Scripts.Any(scheduledScript =>
            string.IsNullOrWhiteSpace(scheduledScript.RepositoryPath) || string.IsNullOrWhiteSpace(scheduledScript.Shell) ||
            string.IsNullOrWhiteSpace(scheduledScript.Script) || scheduledScript.TimeoutMinutes < 1);
}
