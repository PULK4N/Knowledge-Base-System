using ActionModule.API;
using ActionModule.Shared;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using ProjectModule.API.Requests;
using ProjectModule.Application.Commands;
using ProjectModule.Application.Exceptions;

namespace ProjectModule.API.Controllers;

/// <summary>The administrator writes to a project's sandbox agent.</summary>
[ApiController]
[Route("api/projects/{projectId:guid}/sandboxes/{sandboxId:guid}/messages")]
[Route("api/projects/{projectId:guid}/sandbox/sandboxes/{sandboxId:guid}/messages")]
public sealed class ProjectSandboxMessagesController(
    IExecutorProvider executorProvider
) : ActionController(executorProvider)
{
    [HttpPost]
    public async Task<ActionResult<SandboxMessageSentResult>> Send(
        Guid projectId,
        Guid sandboxId,
        [FromBody] SendSandboxMessageRequest request,
        [FromServices] SendSandboxMessageCommand command
    )
    {
        command.ProjectId = projectId;
        command.SandboxId = sandboxId;
        command.ThreadId = request.ThreadId;
        command.Text = request.Text;
        command.Interrupt = request.Interrupt;
        try
        {
            return Ok(await Execute(command));
        }
        catch (SandboxServerException error)
        {
            return Failed(error);
        }
    }

    [HttpPost("~/api/projects/{projectId:guid}/sandboxes/{sandboxId:guid}/sessions/{threadId:guid}/stop")]
    public async Task<IActionResult> Stop(
        Guid projectId,
        Guid sandboxId,
        Guid threadId,
        [FromServices] StopSandboxSessionCommand command
    )
    {
        command.ProjectId = projectId;
        command.SandboxId = sandboxId;
        command.ThreadId = threadId;
        try
        {
            await Execute(command);
            return NoContent();
        }
        catch (SandboxServerException error)
        {
            return Failed(error);
        }
    }

    private ObjectResult Failed(SandboxServerException error) =>
        StatusCode(error is SandboxUnreachableException
            ? StatusCodes.Status503ServiceUnavailable
            : StatusCodes.Status409Conflict, new { message = error.Message });
}
