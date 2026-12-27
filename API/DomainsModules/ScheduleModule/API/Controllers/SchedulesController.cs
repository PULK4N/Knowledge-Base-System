using ActionModule.API;
using ActionModule.Shared;
using ActionModule.Shared.Models;
using EventSourcing.Shared.Exceptions;
using Microsoft.AspNetCore.Mvc;
using ScheduleModule.API.Requests;
using ScheduleModule.Application.Commands;
using ScheduleModule.Application.DTOs;
using ScheduleModule.Application.Queries;
using ScheduleModule.Domain;

namespace ScheduleModule.API.Controllers;

[ApiController]
[Route("api/schedules")]
public sealed class SchedulesController(IExecutorProvider executorProvider) : ActionController(executorProvider)
{
    [HttpGet]
    public Task<ActionResult<PagedResult<ScheduleDto>>> List(
        [FromQuery] ScheduleListRequest request, [FromServices] ListSchedulesQuery query)
    {
        query.ProjectId = request.ProjectId;
        query.Status = request.Status;
        query.Search = request.Search;
        query.Page = request.Page;
        query.PageSize = request.PageSize;
        return Respond(query);
    }

    [HttpGet("{id:guid}")]
    public Task<ActionResult<ScheduleDto>> Get(Guid id, [FromServices] GetScheduleQuery query)
    {
        query.Id = id;
        return Respond(query);
    }

    [HttpGet("preview")]
    public Task<ActionResult<List<DateTimeOffset>>> Preview(
        [FromQuery] string cron, [FromQuery] string timeZone, [FromServices] PreviewScheduleQuery query)
    {
        query.Cron = cron;
        query.TimeZone = timeZone;
        return Respond(query);
    }

    [HttpPost]
    public async Task<ActionResult<ScheduleDto>> Create(
        [FromBody] ScheduleInput input, [FromServices] SaveScheduleCommand command)
    {
        command.Input = input;
        var response = await Respond(command);
        if (response.Value is not { } schedule)
            return response;
        return CreatedAtAction(nameof(Get), new { id = schedule.Id }, schedule);
    }

    [HttpPut("{id:guid}")]
    public Task<ActionResult<ScheduleDto>> Edit(Guid id, [FromQuery] uint revision,
        [FromBody] ScheduleInput input, [FromServices] SaveScheduleCommand command)
    {
        command.Id = id;
        command.Revision = revision;
        command.Input = input;
        return Respond(command);
    }

    [HttpPost("{id:guid}/pause")]
    public Task<ActionResult<ScheduleDto>> Pause(
        Guid id, [FromQuery] uint revision, [FromServices] ChangeScheduleStatusCommand command) =>
        ChangeStatus(id, revision, ScheduleStatus.Paused, command);

    [HttpPost("{id:guid}/resume")]
    public Task<ActionResult<ScheduleDto>> Resume(
        Guid id, [FromQuery] uint revision, [FromServices] ChangeScheduleStatusCommand command) =>
        ChangeStatus(id, revision, ScheduleStatus.Enabled, command);

    [HttpDelete("{id:guid}")]
    public Task<ActionResult<ScheduleDto>> Cancel(
        Guid id, [FromQuery] uint revision, [FromServices] ChangeScheduleStatusCommand command) =>
        ChangeStatus(id, revision, ScheduleStatus.Cancelled, command);

    [HttpPost("{id:guid}/runs")]
    public Task<ActionResult<ScheduleRunDto>> Run(
        Guid id, [FromQuery] uint revision, [FromServices] RunScheduleCommand command)
    {
        command.Id = id;
        command.Revision = revision;
        return Respond(command);
    }

    [HttpGet("{id:guid}/runs")]
    public Task<ActionResult<PagedResult<ScheduleRunDto>>> History(Guid id, [FromQuery] int? page,
        [FromQuery] int? pageSize, [FromServices] ListScheduleRunsQuery query)
    {
        query.Id = id;
        query.Page = page ?? Pagination.DefaultPage;
        query.PageSize = pageSize ?? Pagination.DefaultPageSize;
        return Respond(query);
    }

    private Task<ActionResult<ScheduleDto>> ChangeStatus(
        Guid id, uint revision, ScheduleStatus status, ChangeScheduleStatusCommand command)
    {
        command.Id = id;
        command.Revision = revision;
        command.Status = status;
        return Respond(command);
    }

    private async Task<ActionResult<T>> Respond<T>(IAction<T> action)
    {
        try
        {
            return await Execute(action);
        }
        catch (KeyNotFoundException error)
        {
            return NotFound(error.Message);
        }
        catch (EventValidationException error)
        {
            return Conflict(error.ValidationResults.First().FailureReason);
        }
        catch (InvalidOperationException error)
        {
            return BadRequest(error.Message);
        }
    }
}
