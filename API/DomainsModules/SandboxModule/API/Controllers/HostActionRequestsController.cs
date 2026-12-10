using ActionModule.API;
using ActionModule.Shared;
using Microsoft.AspNetCore.Mvc;
using SandboxModule.Application.DTOs;
using SandboxModule.Application.Queries;

namespace SandboxModule.API.Controllers;

/// <summary>Agents outside a sandbox wait here for the result of a host action they requested.</summary>
[ApiController]
[Route("api/sandbox/requests")]
public sealed class HostActionRequestsController(
    IExecutorProvider executorProvider
) : ActionController(executorProvider)
{
    /// <summary>
    /// Blocks until the request completes or the Default Wait Time from settings runs out; then
    /// <c>completed</c> is false and <c>status</c> says where the request is. 404 when the request is
    /// unknown, or still open but requested before the API restarted.
    /// </summary>
    [HttpGet("{requestId:guid}/wait")]
    public async Task<ActionResult<HostActionWaitResult>> Wait(
        Guid requestId,
        [FromServices] WaitForHostActionQuery query
    )
    {
        query.RequestId = requestId;
        query.Aborted = HttpContext.RequestAborted;
        var result = await Execute(query);
        return result is null ? NotFound() : Ok(result);
    }
}
