using ActionModule.API;
using ActionModule.Shared;
using Microsoft.AspNetCore.Mvc;
using SandboxModule.API.Requests;
using SandboxModule.Application.Commands;
using SandboxModule.Application.DTOs;
using SandboxModule.Application.Queries;

namespace SandboxModule.API.Controllers;

/// <summary>A sandbox agent's supervisor reads its own queue here and acknowledges what it handled.</summary>
[ApiController]
[Route("api/sandbox/messages")]
public sealed class SandboxMessagesController(
    IExecutorProvider executorProvider
) : ActionController(executorProvider)
{
    /// <summary>Waits up to <paramref name="wait"/> seconds (at most 25) for the next message.</summary>
    [HttpGet]
    public async Task<ActionResult<List<AgentMessageDto>>> Pull(
        [FromQuery] int wait,
        [FromServices] PullAgentMessagesQuery query
    )
    {
        query.WaitSeconds = wait;
        return Ok(await Execute(query));
    }

    [HttpPost("{deliveryId:guid}/ack")]
    public async Task<IActionResult> Acknowledge(
        Guid deliveryId,
        [FromServices] AcknowledgeAgentMessageCommand command
    )
    {
        command.DeliveryId = deliveryId;
        return await Execute(command) ? NoContent() : NotFound();
    }
}
