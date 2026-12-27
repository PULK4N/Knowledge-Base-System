using EventSourcing.Core;
using EventSourcing.Shared.Models;
using ScheduleModule.Application.DTOs;
using ScheduleModule.Domain;
using ScheduleModule.Domain.Events;
using TaskModule.Application;
using TaskModule.Application.DTOs;
using TaskModule.Domain;
using TaskModule.Shared;

namespace ScheduleModule.Application;

public sealed class ScheduleRunner(
    StateMachineHandler handler, TaskReader reader, SequenceFactory sequences, TimeProvider clock)
{
    public async Task<ScheduleRunDto> Run(ScheduledJob scheduledJob, EventExecutor executor, bool manual)
    {
        var now = clock.GetUtcNow();
        var definition = scheduledJob.Definition;
        var nextRun = scheduledJob.NextRun;
        if (!manual && definition.Cron.Length > 0)
            nextRun = ScheduleCalendar.Upcoming(definition.Cron, definition.TimeZone, now, 1)[0];

        var steps = ScheduleInput.ToSteps(definition);
        var skipReason = await CheckAvailability(scheduledJob, steps);
        if (manual && skipReason.Length > 0)
            throw new InvalidOperationException(skipReason);

        var dueAt = manual ? now : scheduledJob.NextRun;
        var finishes = !manual && definition.Cron.Length == 0;
        return skipReason.Length > 0
            ? await Skip(scheduledJob, executor, dueAt, now, skipReason, nextRun, finishes)
            : await Start(scheduledJob, executor, dueAt, now, manual, nextRun, finishes);
    }

    private async Task<ScheduleRunDto> Skip(ScheduledJob scheduledJob, EventExecutor executor, DateTimeOffset dueAt,
        DateTimeOffset now, string skipReason, DateTimeOffset nextRun, bool finishes)
    {
        var skipped = new ScheduleRunSkippedV1(
            scheduledJob.Id, scheduledJob.Revision, dueAt, now, skipReason, nextRun);
        await handler.ExecuteEvents(
            new List<EventPayload> { Schedules.Payload(executor, skipped) }
                .Concat(Finish(scheduledJob, executor, finishes)).ToList());
        return new ScheduleRunDto(dueAt, now, false, null, skipReason);
    }

    private async Task<ScheduleRunDto> Start(ScheduledJob scheduledJob, EventExecutor executor, DateTimeOffset dueAt,
        DateTimeOffset now, bool manual, DateTimeOffset nextRun, bool finishes)
    {
        var taskId = new TaskId(AggregateId.New().Value);
        var started = new ScheduleRunStartedV1(
            scheduledJob.Id, scheduledJob.Revision, dueAt, now, manual, taskId, nextRun);
        var definition = scheduledJob.Definition;
        // The run and both task events commit together. A lost revision race cannot enqueue a task.
        await handler.ExecuteEvents(
            new List<EventPayload> { Schedules.Payload(executor, started) }
                .Concat(Finish(scheduledJob, executor, finishes))
                .Concat(SequenceFactory.Start(executor, AggregateId.FromDatabaseGuid(taskId.Value),
                    definition.ProjectId, definition.Name, ScheduleInput.ToSteps(definition))).ToList());
        return new ScheduleRunDto(dueAt, now, manual, taskId.Value, string.Empty);
    }

    private static List<EventPayload> Finish(ScheduledJob scheduledJob, EventExecutor executor, bool finishes) =>
        finishes ? [Schedules.Payload(executor, new ScheduleFinishedV1(scheduledJob.Id))] : [];

    private async Task<string> CheckAvailability(ScheduledJob scheduledJob, List<SequenceStepDto> steps)
    {
        if (scheduledJob.LastTaskId != default)
        {
            var taskStateData = await reader.GetTaskStateData(scheduledJob.LastTaskId);
            if (taskStateData.Status is not (TaskRunStatus.Completed or TaskRunStatus.Failed))
                return "The previous run is still active.";
        }

        try
        {
            await sequences.CheckSteps(scheduledJob.Definition.ProjectId, steps);
            return string.Empty;
        }
        catch (InvalidOperationException error)
        {
            return error.Message;
        }
    }
}
