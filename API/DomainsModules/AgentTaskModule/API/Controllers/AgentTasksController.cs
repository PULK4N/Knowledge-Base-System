using ActionModule.API;
using ActionModule.Shared;
using AgentTaskModule.API.Requests;
using AgentTaskModule.Application.Commands;
using AgentTaskModule.Application.DTOs;
using AgentTaskModule.Application.Queries;
using Microsoft.AspNetCore.Mvc;

namespace AgentTaskModule.API.Controllers;

[ApiController]
[Route("api/agent-tasks")]
public sealed class AgentTasksController(IExecutorProvider executorProvider) : ActionController(executorProvider)
{
    [HttpGet("{rootTaskId:guid}")]
    public async Task<ActionResult<AgentTaskTreeDto>> Tree(Guid rootTaskId, [FromServices] GetAgentTaskTreeQuery query)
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
