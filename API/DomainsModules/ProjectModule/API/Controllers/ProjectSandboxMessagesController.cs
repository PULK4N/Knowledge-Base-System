using ActionModule.API;
using ActionModule.Shared;
using Microsoft.AspNetCore.Mvc;
using ProjectModule.API.Requests;
using ProjectModule.Application.Commands;
using ProjectModule.Application.DTOs;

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
        return Ok(await Execute(command));
    }
}
