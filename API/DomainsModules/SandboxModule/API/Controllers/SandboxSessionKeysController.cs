using ActionModule.API;
using ActionModule.Shared;
using IdentityModule.Application.DTOs;
using Microsoft.AspNetCore.Mvc;
using SandboxModule.Application.Commands;

namespace SandboxModule.API.Controllers;

[ApiController]
[Route("api/projects/{projectId:guid}/sandboxes/{sandboxId:guid}/session-key")]
public sealed class SandboxSessionKeysController(IExecutorProvider executorProvider)
    : ActionController(executorProvider)
{
    [HttpPost]
    public async Task<ActionResult<SessionKeyDto>> Generate(
        Guid projectId,
        Guid sandboxId,
        [FromServices] GenerateSandboxSessionKeyCommand command)
    {
        command.ProjectId = projectId;
        command.SandboxId = sandboxId;
        try
        {
            return Ok(await Execute(command));
        }
        catch (InvalidOperationException)
        {
            return NotFound();
        }
    }
}
