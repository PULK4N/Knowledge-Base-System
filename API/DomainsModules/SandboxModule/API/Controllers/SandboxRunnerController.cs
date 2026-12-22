using ActionModule.API;
using ActionModule.Shared;
using Microsoft.AspNetCore.Mvc;
using SandboxModule.API.Requests;
using SandboxModule.Application.Commands;
using SandboxModule.Application.DTOs;
using SandboxModule.Application.Queries;

namespace SandboxModule.API.Controllers;

/// <summary>What the host runner polls: the sandboxes to keep and the runs to start.</summary>
[ApiController]
[Route("api/sandbox/runner")]
public sealed class SandboxRunnerController(
    IExecutorProvider executorProvider
) : ActionController(executorProvider)
{
    [HttpGet("sandboxes")]
    public async Task<ActionResult<List<RunnerSandboxDto>>> GetSandboxes(
        [FromServices] GetRunnerSandboxesQuery query
    ) =>
        Ok(await Execute(query));

    /// <summary>At most one queued run per named repository folder; each run is handed out once.</summary>
    [HttpGet("requests")]
    public async Task<ActionResult<List<HostActionRequestDto>>> GetRequests(
        [FromQuery] List<string> repositoryPath,
        [FromServices] PullHostActionRequestsQuery query
    )
    {
        query.RepositoryPaths = repositoryPath;
        return Ok(await Execute(query));
    }

    [HttpPost("requests/{requestId:guid}/complete")]
    public async Task<IActionResult> Complete(
        Guid requestId,
        [FromBody] CompleteHostActionRequest request,
        [FromServices] CompleteHostActionRequestCommand command
    )
    {
        if (request.Request.Id != requestId)
            return BadRequest();
        command.Request = request.Request;
        command.Outcome = request.Outcome;
        command.ExitCode = request.ExitCode;
        command.Files = request.Files ?? [];
        await Execute(command);
        return NoContent();
    }
}
