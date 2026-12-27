namespace ScheduleModule.Domain.Tests;

public sealed class ScheduleCalendarTests
{
    // Berlin skips 02:00-03:00 on 28 March 2027 and repeats it on 31 October 2027.
    [Theory]
    [InlineData("0 7 * * *", "Europe/Berlin", "2027-03-27T00:00Z", "2027-03-27T06:00Z", "2027-03-28T05:00Z")]
    [InlineData("30 2 * * *", "Europe/Berlin", "2027-03-27T12:00Z", "2027-03-28T01:00Z", "2027-03-29T00:30Z")]
    [InlineData("30 2 * * *", "Europe/Berlin", "2027-10-30T12:00Z", "2027-10-31T00:30Z", "2027-11-01T01:30Z")]
    [InlineData("0 7 * * 1-5", "UTC", "2027-01-01T08:00Z", "2027-01-04T07:00Z", "2027-01-05T07:00Z")]
    [InlineData("0 7 * * *", "UTC", "2027-01-04T07:00Z", "2027-01-05T07:00Z", "2027-01-06T07:00Z")]
    public void Upcoming_times_follow_the_local_clock(string cron, string timeZone, string after, string first, string second) =>
        Assert.Equal([DateTimeOffset.Parse(first), DateTimeOffset.Parse(second)],
            ScheduleCalendar.Upcoming(cron, timeZone, DateTimeOffset.Parse(after), 2));

    [Theory]
    [InlineData("0 7 * * *", "Mars/Base")]
    [InlineData("0 7 * * *", "")]
    [InlineData("0 0 7 * * *", "UTC")]
    [InlineData("0 25 * * *", "UTC")]
    [InlineData("0 0 30 2 *", "UTC")]
    [InlineData("", "UTC")]
    public void Unusable_schedule_is_refused(string cron, string timeZone) =>
        Assert.Throws<InvalidOperationException>(() =>
            ScheduleCalendar.Upcoming(cron, timeZone, ScheduleTestStream.Due, 1));
}
