using Cronos;

namespace ScheduleModule.Domain;

public static class ScheduleCalendar
{
    public static List<DateTimeOffset> Upcoming(string cron, string timeZone, DateTimeOffset after, int count)
    {
        if (string.IsNullOrWhiteSpace(timeZone) || !TimeZoneInfo.TryFindSystemTimeZoneById(timeZone, out var zone))
            throw new InvalidOperationException("Choose a valid time zone.");

        if (string.IsNullOrWhiteSpace(cron) || cron.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Length != 5)
            throw new InvalidOperationException("Provide five cron fields, starting with minutes.");

        CronExpression expression;
        try
        {
            expression = CronExpression.Parse(cron);
        }
        catch (CronFormatException)
        {
            throw new InvalidOperationException("Invalid cron expression.");
        }

        var occurrences = new List<DateTimeOffset>();
        while (occurrences.Count < count && expression.GetNextOccurrence(after, zone) is { } next)
        {
            after = next.ToUniversalTime();
            occurrences.Add(after);
        }
        if (occurrences.Count == 0)
            throw new InvalidOperationException("This schedule has no future occurrence.");
        return occurrences;
    }
}
