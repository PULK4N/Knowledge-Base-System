using ActionModule.Shared;
using ActionModule.Shared.Models;
using ScheduleModule.Application.DTOs;

namespace ScheduleModule.Application.Commands;

public sealed class RunScheduleCommand(Schedules schedules, ScheduleRunner runner) : Command<ScheduleRunDto>
{
    public Guid Id { get; set; }
    public uint Revision { get; set; }

    public override Task<bool> IsAuthorized(Executor executor) => Schedules.CanManage(executor);

    protected override async Task<ScheduleRunDto> ExecuteInternal(Executor executor)
    {
        var scheduledJob = await schedules.Get(Id);
        if (scheduledJob.Revision != Revision)
            throw new InvalidOperationException("The schedule changed. Refresh before starting it.");
        return await runner.Run(scheduledJob, executor.Id, manual: true);
    }
}
