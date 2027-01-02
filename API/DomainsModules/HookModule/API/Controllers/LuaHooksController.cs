using ActionModule.API;
using ActionModule.Shared;
using ActionModule.Shared.Models;
using EventSourcing.Shared.Exceptions;
using HookModule.API.Requests;
using HookModule.Application.Commands;
using HookModule.Application.DTOs;
using HookModule.Application.Queries;
using Microsoft.AspNetCore.Mvc;

namespace HookModule.API.Controllers;

[ApiController]
[Route("api/lua-hooks")]
public sealed class LuaHooksController(IExecutorProvider executorProvider) : ActionController(executorProvider)
{
    [HttpGet]
    public Task<ActionResult<List<LuaHookListItemDto>>> List([FromServices] ListLuaHooksQuery query) => Respond(query);

    /// <summary>The events a hook can be linked to.</summary>
    [HttpGet("events")]
    public Task<ActionResult<List<HookEventDto>>> Events([FromServices] ListHookEventsQuery query) => Respond(query);

    [HttpGet("{id:guid}")]
    public Task<ActionResult<LuaHookDto>> Get(Guid id, [FromServices] GetLuaHookQuery query)
    {
        query.Id = id;
        return Respond(query);
    }

    [HttpPost]
    public Task<ActionResult<LuaHookDto>> Create(
        [FromBody] CreateLuaHookRequest request, [FromServices] CreateLuaHookCommand command)
    {
        command.Name = request.Name;
        command.EventName = request.EventName;
        command.Script = request.Script;
        command.IsEnabled = request.IsEnabled;
        return Respond(command);
    }

    [HttpPut("{id:guid}")]
    public Task<ActionResult<LuaHookDto>> Update(
        Guid id, [FromBody] UpdateLuaHookRequest request, [FromServices] UpdateLuaHookCommand command)
    {
        command.Id = id;
        command.Name = request.Name;
        command.EventName = request.EventName;
        command.Script = request.Script;
        return Respond(command);
    }

    [HttpPost("{id:guid}/enable")]
    public Task<ActionResult<LuaHookDto>> Enable(Guid id, [FromServices] SetLuaHookEnabledCommand command) =>
        SetEnabled(id, true, command);

    [HttpPost("{id:guid}/disable")]
    public Task<ActionResult<LuaHookDto>> Disable(Guid id, [FromServices] SetLuaHookEnabledCommand command) =>
        SetEnabled(id, false, command);

    [HttpDelete("{id:guid}")]
    public Task<ActionResult<LuaHookDto>> Delete(Guid id, [FromServices] DeleteLuaHookCommand command)
    {
        command.Id = id;
        return Respond(command);
    }

    /// <summary>Runs a script once, saved or not. Its HTTP requests are really sent.</summary>
    [HttpPost("test")]
    public Task<ActionResult<LuaHookRunResult>> Test(
        [FromBody] TestLuaHookRequest request, [FromServices] TestLuaHookCommand command)
    {
        command.Script = request.Script;
        command.Event = request.Event;
        command.State = request.State;
        return Respond(command);
    }

    /// <summary>Keeps the values to test the hook with; running a test does not save them.</summary>
    [HttpPut("{id:guid}/test-data")]
    public Task<ActionResult<LuaHookDto>> SaveTestData(
        Guid id, [FromBody] SaveLuaHookTestDataRequest request, [FromServices] SaveLuaHookTestDataCommand command)
    {
        command.Id = id;
        command.TestEvent = request.TestEvent;
        command.TestState = request.TestState;
        return Respond(command);
    }

    private Task<ActionResult<LuaHookDto>> SetEnabled(Guid id, bool isEnabled, SetLuaHookEnabledCommand command)
    {
        command.Id = id;
        command.IsEnabled = isEnabled;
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
            return NotFound(new { message = error.Message });
        }
        catch (EventValidationException error)
        {
            return Conflict(new { message = error.ValidationResults.First().FailureReason });
        }
        catch (InvalidOperationException error)
        {
            return BadRequest(new { message = error.Message });
        }
    }
}
