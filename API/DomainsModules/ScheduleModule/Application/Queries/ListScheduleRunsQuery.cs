using ActionModule.Shared;
using ActionModule.Shared.Models;
using ScheduleModule.Application.DTOs;

namespace ScheduleModule.Application.Queries;

public sealed class ListScheduleRunsQuery(Schedules schedules) : PagedQuery<ScheduleRunDto>
{
    public Guid Id { get; set; }

    public override Task<bool> IsAuthorized(Executor executor) => Schedules.CanManage(executor);

    protected override async Task<PagedResult<ScheduleRunDto>> ExecuteInternal(Executor executor)
    {
        var scheduledJob = await schedules.Get(Id);
        var page = new PageRequest(Page, PageSize);
        return page.FromOrdered(scheduledJob.History.AsEnumerable().Reverse()).Map(ScheduleRunDto.FromOccurrence);
    }
}
