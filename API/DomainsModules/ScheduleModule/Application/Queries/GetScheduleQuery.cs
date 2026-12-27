using ActionModule.Shared;
using ActionModule.Shared.Models;
using ScheduleModule.Application.DTOs;

namespace ScheduleModule.Application.Queries;

public sealed class GetScheduleQuery(Schedules schedules) : Query<ScheduleDto>
{
    public Guid Id { get; set; }

    public override Task<bool> IsAuthorized(Executor executor) => Schedules.CanManage(executor);

    protected override async Task<ScheduleDto> ExecuteInternal(Executor executor) =>
        ScheduleDto.FromStateData(await schedules.Get(Id), includeSteps: true);
}
