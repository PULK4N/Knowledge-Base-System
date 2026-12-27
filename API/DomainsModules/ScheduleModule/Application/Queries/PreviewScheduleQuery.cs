using ActionModule.Shared;
using ActionModule.Shared.Models;
using ScheduleModule.Domain;

namespace ScheduleModule.Application.Queries;

public sealed class PreviewScheduleQuery(TimeProvider clock) : Query<List<DateTimeOffset>>
{
    public string Cron { get; set; } = string.Empty;
    public string TimeZone { get; set; } = string.Empty;

    public override Task<bool> IsAuthorized(Executor executor) => Schedules.CanManage(executor);

    protected override Task<List<DateTimeOffset>> ExecuteInternal(Executor executor) =>
        Task.FromResult(ScheduleCalendar.Upcoming(Cron, TimeZone, clock.GetUtcNow(), 3));
}
