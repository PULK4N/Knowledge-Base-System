using ActionModule.API;
using ActionModule.Shared;
using ActionModule.Shared.Models;
using TaskModule.API.Requests;
using TaskModule.Application.Commands;
using TaskModule.Application.DTOs;
using TaskModule.Application.Queries;
using Microsoft.AspNetCore.Mvc;

namespace TaskModule.API.Controllers;

[ApiController]
[Route("api/agent-tasks")]
public sealed class TasksController(IExecutorProvider executorProvider) : ActionController(executorProvider)
{
    [HttpGet("sequences")]
    public async Task<ActionResult<PagedResult<SequenceSummary>>> List(
        [FromQuery] SequenceListRequest request, [FromServices] ListSequencesQuery query)
    {
        query.ProjectId = request.ProjectId;
        query.Completed = request.Completed;
        query.Search = request.Search;
        query.Page = request.Page;
        query.PageSize = request.PageSize;
        return await Execute(query);
    }

    [HttpPost("sequences")]
    public async Task<ActionResult<Guid>> StartSequence([FromBody] StartAgentSequenceRequest body,
        [FromServices] StartAgentSequenceCommand command)
    {
        command.ProjectId = body.ProjectId;
        command.Name = body.Name;
        command.Steps = body.Steps;
        try
        {
            var rootTaskId = await Execute(command);
            return CreatedAtAction(nameof(Tree), new { rootTaskId }, rootTaskId);
        }
        catch (UnauthorizedAccessException)
        {
            return Forbid();
        }
        catch (InvalidOperationException error)
        {
            return BadRequest(error.Message);
        }
    }

    [HttpGet("{rootTaskId:guid}")]
    public async Task<ActionResult<TaskTreeDto>> Tree(Guid rootTaskId, [FromServices] GetTaskTreeQuery query)
    {
        query.RootTaskId = rootTaskId;
        try
        {
            return Ok(await Execute(query));
        }
        catch (InvalidOperationException)
        {
            return NotFound();
        }
    }

    /// <summary>The host runner reports the start and the end of a script it took from a folder's queue.</summary>
    [HttpPost("{rootTaskId:guid}/scripts/{taskId:guid}/start")]
    public async Task<ActionResult<bool>> ScriptStarted(
        Guid rootTaskId, Guid taskId, [FromServices] ReportScriptStartedCommand command)
    {
        command.RootTaskId = rootTaskId;
        command.TaskId = taskId;
        return Ok(await Execute(command));
    }

    [HttpPost("{rootTaskId:guid}/scripts/{taskId:guid}/end")]
    public async Task<ActionResult<bool>> ScriptEnded(Guid rootTaskId, Guid taskId,
        [FromBody] ReportScriptEndedRequest body, [FromServices] ReportScriptEndedCommand command)
    {
        command.RootTaskId = rootTaskId;
        command.TaskId = taskId;
        command.Outcome = body.Outcome;
        command.ExitCode = body.ExitCode ?? 0;
        command.Output = body.Output;
        return Ok(await Execute(command));
    }

    /// <summary>Under the supervisor route because the supervisor key is accepted only there.</summary>
    [HttpPost("~/api/sandboxes/supervisor/tasks/threads")]
    public async Task<ActionResult<bool>> BindThread([FromBody] BindAgentTaskThreadRequest body,
        [FromServices] BindAgentTaskThreadCommand command)
    {
        command.RootTaskId = body.RootTaskId;
        command.TaskId = body.TaskId;
        command.ThreadId = body.ThreadId;
        return Ok(await Execute(command));
    }
}
