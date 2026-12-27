using System.ComponentModel;
using ActionModule.Shared;
using ActionModule.Shared.Models;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using ScheduleModule.Application.Commands;
using ScheduleModule.Application.DTOs;
using ScheduleModule.Application.Queries;
using ScheduleModule.Domain;

namespace ScheduleModule.MCP;

/// <summary>Schedules for administrator agents outside a sandbox; the commands and queries refuse everyone else.</summary>
public static class ScheduleMcpFunctions
{
    private const string InputRules =
        " Set either cron, five fields in the given time zone, or runAt for a single run. Steps run one after another; "
        + "the agents and scripts of one step run at the same time. Scripts run on the host with bash or pwsh, in one "
        + "of the project's repository folders.";
    private const string RevisionRule =
        " Takes the revision from schedule_get; a change based on an older revision is refused.";

    public static List<AIFunction> Create() =>
    [
        Create(List, "schedule_list",
            "Lists schedules without their steps, last changed first, with optional project, status and name filters."),
        Create(Get, "schedule_get", "Gets one schedule with its steps, revision, next times and last run."),
        Create(Preview, "schedule_preview", "Gives the next three times of a cron expression in a time zone."),
        Create(Add, "schedule_create", "Creates a schedule." + InputRules),
        Create(Update, "schedule_update",
            "Replaces a schedule's name, times and steps; its project cannot change." + InputRules + RevisionRule),
        Create(Pause, "schedule_pause", "Pauses a schedule." + RevisionRule),
        Create(Resume, "schedule_resume", "Resumes a paused schedule." + RevisionRule),
        Create(Cancel, "schedule_cancel", "Ends a schedule for good. This cannot be undone." + RevisionRule),
        Create(StartRun, "schedule_run_start",
            "Starts a schedule now and keeps its next time. Refused while its previous run is active." + RevisionRule),
        Create(ListRuns, "schedule_run_list",
            "Lists a schedule's runs, newest first: the task each one started, or why it was skipped.")
    ];

    private static AIFunction Create(Delegate method, string name, string description) =>
        AIFunctionFactory.Create(method, new AIFunctionFactoryOptions { Name = name, Description = description });

    private static Task<PagedResult<ScheduleDto>> List(
        IServiceProvider services,
        Guid? projectId = null,
        ScheduleStatus? status = null,
        [Description("Text in the schedule's name.")] string? search = null,
        int page = Pagination.DefaultPage,
        int pageSize = Pagination.DefaultPageSize)
    {
        var query = services.GetRequiredService<ListSchedulesQuery>();
        query.ProjectId = projectId;
        query.Status = status;
        query.Search = search;
        query.Page = page;
        query.PageSize = pageSize;
        return Execute(services, query);
    }

    private static Task<ScheduleDto> Get(IServiceProvider services, Guid scheduleId)
    {
        var query = services.GetRequiredService<GetScheduleQuery>();
        query.Id = scheduleId;
        return Execute(services, query);
    }

    private static Task<List<DateTimeOffset>> Preview(IServiceProvider services, string cron, string timeZone)
    {
        var query = services.GetRequiredService<PreviewScheduleQuery>();
        query.Cron = cron;
        query.TimeZone = timeZone;
        return Execute(services, query);
    }

    private static Task<ScheduleDto> Add(IServiceProvider services, ScheduleInput schedule)
    {
        var command = services.GetRequiredService<SaveScheduleCommand>();
        command.Input = schedule;
        return Execute(services, command);
    }

    private static Task<ScheduleDto> Update(
        IServiceProvider services, Guid scheduleId, uint revision, ScheduleInput schedule)
    {
        var command = services.GetRequiredService<SaveScheduleCommand>();
        command.Id = scheduleId;
        command.Revision = revision;
        command.Input = schedule;
        return Execute(services, command);
    }

    private static Task<ScheduleDto> Pause(IServiceProvider services, Guid scheduleId, uint revision) =>
        ChangeStatus(services, scheduleId, revision, ScheduleStatus.Paused);

    private static Task<ScheduleDto> Resume(IServiceProvider services, Guid scheduleId, uint revision) =>
        ChangeStatus(services, scheduleId, revision, ScheduleStatus.Enabled);

    private static Task<ScheduleDto> Cancel(IServiceProvider services, Guid scheduleId, uint revision) =>
        ChangeStatus(services, scheduleId, revision, ScheduleStatus.Cancelled);

    private static Task<ScheduleRunDto> StartRun(IServiceProvider services, Guid scheduleId, uint revision)
    {
        var command = services.GetRequiredService<RunScheduleCommand>();
        command.Id = scheduleId;
        command.Revision = revision;
        return Execute(services, command);
    }

    private static Task<PagedResult<ScheduleRunDto>> ListRuns(
        IServiceProvider services,
        Guid scheduleId,
        int page = Pagination.DefaultPage,
        int pageSize = Pagination.DefaultPageSize)
    {
        var query = services.GetRequiredService<ListScheduleRunsQuery>();
        query.Id = scheduleId;
        query.Page = page;
        query.PageSize = pageSize;
        return Execute(services, query);
    }

    private static Task<ScheduleDto> ChangeStatus(
        IServiceProvider services, Guid scheduleId, uint revision, ScheduleStatus status)
    {
        var command = services.GetRequiredService<ChangeScheduleStatusCommand>();
        command.Id = scheduleId;
        command.Revision = revision;
        command.Status = status;
        return Execute(services, command);
    }

    private static async Task<T> Execute<T>(IServiceProvider services, IAction<T> action) =>
        await action.Execute(await services.GetRequiredService<IExecutorProvider>().GetExecutor());
}
