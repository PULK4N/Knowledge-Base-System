using ActionModule.API;
using ActionModule.Shared;
using EventSourcing.Shared.Exceptions;
using Microsoft.AspNetCore.Mvc;
using SandboxModule.API.Requests;
using SandboxModule.Application.Commands;
using SandboxModule.Application.DTOs;
using SandboxModule.Application.Queries;

namespace SandboxModule.API.Controllers;

/// <summary>What the host runner polls: the sandboxes to keep and the requests to run.</summary>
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

    [HttpGet("requests")]
    public async Task<ActionResult<List<HostActionRequestDto>>> GetRequests(
        [FromQuery] List<string> repositoryPath,
        [FromServices] GetOpenHostActionRequestsQuery query
    )
    {
        query.RepositoryPaths = repositoryPath;
        return Ok(await Execute(query));
    }

    /// <summary>409 when another runner, or an earlier call, already took the request.</summary>
    [HttpPost("requests/{requestId:guid}/claim")]
    public async Task<ActionResult<HostActionRequestDto>> Claim(
        Guid requestId,
        [FromServices] ClaimHostActionRequestCommand command
    )
    {
        command.RequestId = requestId;
        try
        {
            return Ok(await Execute(command));
        }
        catch (EventValidationException error)
        {
            return Conflict(new ProblemDetails { Title = "Conflict", Detail = error.Message, Status = 409 });
        }
    }

    [HttpPost("requests/{requestId:guid}/complete")]
    public async Task<IActionResult> Complete(
        Guid requestId,
        [FromBody] CompleteHostActionRequest request,
        [FromServices] CompleteHostActionRequestCommand command
    )
    {
        command.RequestId = requestId;
        command.Outcome = request.Outcome;
        command.ExitCode = request.ExitCode;
        command.DurationSeconds = request.DurationSeconds;
        command.Files = request.Files ?? [];
        try
        {
            await Execute(command);
            return NoContent();
        }
        catch (EventValidationException error)
        {
            return Conflict(new ProblemDetails { Title = "Conflict", Detail = error.Message, Status = 409 });
        }
    }
}
