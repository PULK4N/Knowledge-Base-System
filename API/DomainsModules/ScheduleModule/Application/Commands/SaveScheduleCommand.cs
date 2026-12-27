using ActionModule.Shared;
using ActionModule.Shared.Models;
using EventSourcing.Shared.Interfaces;
using EventSourcing.Shared.Models;
using ScheduleModule.Application.DTOs;
using ScheduleModule.Domain;
using ScheduleModule.Domain.Events;
using TaskModule.Application;

namespace ScheduleModule.Application.Commands;

public sealed class SaveScheduleCommand(Schedules schedules, SequenceFactory sequences, TimeProvider clock)
    : Command<ScheduleDto>
{
    public Guid? Id { get; set; }
    public uint Revision { get; set; }
    public ScheduleInput Input { get; set; } = null!;

    public override Task<bool> IsAuthorized(Executor executor) => Schedules.CanManage(executor);

    public override Task<bool> CanExecute(Executor executor) =>
        Task.FromResult(Id != Guid.Empty && Id.HasValue == (Revision > 0) &&
            Input is not null && !string.IsNullOrWhiteSpace(Input.Name) && !string.IsNullOrWhiteSpace(Input.TimeZone)
            && SequenceFactory.IsValid(Input.ProjectId, Input.Steps));

    protected override async Task<ScheduleDto> ExecuteInternal(Executor executor)
    {
        var definition = Input.ToDefinition();
        var nextRun = FirstOccurrence(definition, clock.GetUtcNow());
        await sequences.CheckAgents(definition.ProjectId, Input.Steps);
        var id = new ScheduleId(Id ?? AggregateId.New().Value);
        IEvent change = Id is null
            ? new ScheduleCreatedV1(id, definition, nextRun)
            : new ScheduleEditedV1(id, Revision, definition, nextRun);
        return ScheduleDto.FromStateData(await schedules.Save(executor.Id, id, change), includeSteps: true);
    }

    private DateTimeOffset FirstOccurrence(ScheduleDefinition definition, DateTimeOffset now)
    {
        if (definition.Cron.Length > 0 && Input.RunAt is null)
            return ScheduleCalendar.Upcoming(definition.Cron, definition.TimeZone, now, 1)[0];

        if (definition.Cron.Length > 0 || Input.RunAt is not { } runAt || runAt <= now)
            throw new InvalidOperationException("Choose either a future run time or a cron expression.");
        if (!TimeZoneInfo.TryFindSystemTimeZoneById(definition.TimeZone, out _))
            throw new InvalidOperationException("Choose a valid time zone.");
        return runAt.ToUniversalTime();
    }
}
