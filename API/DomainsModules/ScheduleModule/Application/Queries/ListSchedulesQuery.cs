using ActionModule.Shared;
using ActionModule.Shared.Models;
using ScheduleModule.Application.DTOs;
using ScheduleModule.Domain;

namespace ScheduleModule.Application.Queries;

public sealed class ListSchedulesQuery(Schedules schedules) : PagedQuery<ScheduleDto>
{
    public Guid? ProjectId { get; set; }
    public ScheduleStatus? Status { get; set; }

    public override Task<bool> IsAuthorized(Executor executor) => Schedules.CanManage(executor);

    protected override async Task<PagedResult<ScheduleDto>> ExecuteInternal(Executor executor)
    {
        var request = CreateEntityQuery((ProjectId, Status), ScheduleSort.UpdatedAt, SortDirection.Descending);
        var scheduleStateData = await schedules.Read();
        var scheduledJobs = scheduleStateData.Jobs.Values.Where(scheduledJob =>
            (request.Filters.ProjectId is null || scheduledJob.Definition.ProjectId.Value == request.Filters.ProjectId) &&
            (request.Filters.Status is null || scheduledJob.Status == request.Filters.Status) &&
            (request.NormalizedSearch is not { } search ||
                scheduledJob.Definition.Name.Contains(search, StringComparison.OrdinalIgnoreCase)));
        var ordered = scheduledJobs.OrderByDescending(scheduledJob => scheduledJob.UpdatedAt)
            .ThenBy(scheduledJob => scheduledJob.Definition.Name).ThenBy(scheduledJob => scheduledJob.Id.Value);
        return request.Page.FromOrdered(ordered).Map(scheduledJob =>
            ScheduleDto.FromStateData(scheduledJob, includeSteps: false));
    }

    private enum ScheduleSort { UpdatedAt }
}
