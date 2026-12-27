using ActionModule.API;
using ActionModule.Shared;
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
