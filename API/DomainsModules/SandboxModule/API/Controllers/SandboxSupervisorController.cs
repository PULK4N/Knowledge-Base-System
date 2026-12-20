using ActionModule.API;
using ActionModule.Shared;
using Microsoft.AspNetCore.Mvc;
using SandboxModule.API.Requests;
using SandboxModule.Application.Commands;
using SandboxModule.Application.DTOs;

namespace SandboxModule.API.Controllers;

[ApiController]
[Route("api/sandboxes/supervisor")]
public sealed class SandboxSupervisorController(IExecutorProvider executorProvider) : ActionController(executorProvider)
{
    [HttpPost("~/api/projects/{projectId:guid}/sandboxes/{sandboxId:guid}/provision")]
    public async Task<ActionResult<SandboxProvisioningDto>> Provision(Guid projectId, Guid sandboxId,
        [FromServices] ProvisionSandboxCommand command)
    {
        command.ProjectId = projectId;
        command.SandboxId = sandboxId;
        return Ok(await Execute(command));
    }

    [HttpPost("ready")]
    public async Task<IActionResult> Ready([FromBody] RegisterSandboxAgentsRequest body,
        [FromServices] RegisterSandboxAgentsCommand command)
    {
        command.AgentIds = body.AgentIds;
        return Ok(await Execute(command));
    }

    [HttpPost("threads")]
    public async Task<IActionResult> Assign([FromBody] AssignSandboxThreadRequest body,
        [FromServices] AssignSandboxThreadCommand command)
    {
        command.AgentId = body.AgentId;
        command.ThreadId = body.ThreadId;
        return Ok(await Execute(command));
    }
}
