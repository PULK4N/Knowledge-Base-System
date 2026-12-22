using ActionModule.API;
using ActionModule.Shared;
using IdentityModule.API.Requests;
using IdentityModule.Application.Commands;
using IdentityModule.Application.DTOs;
using IdentityModule.Application.Queries;
using Microsoft.AspNetCore.Mvc;

namespace IdentityModule.API.Controllers;

[ApiController]
[Route("api/agents")]
public sealed class AgentsController(IExecutorProvider executorProvider) : ActionController(executorProvider)
{
    [HttpGet]
    public async Task<ActionResult<List<AgentDto>>> List([FromServices] ListAgentsQuery query) =>
        Ok(await Execute(query));

    [HttpGet("hierarchy")]
    public async Task<ActionResult<AgentHierarchyDto>> Hierarchy([FromServices] GetAgentHierarchyQuery query) =>
        Ok(await Execute(query));

    [HttpPut("{agentId:guid}/delegations")]
    public async Task<ActionResult<AgentHierarchyDto>> SetDelegations(
        Guid agentId,
        [FromBody] SetAgentDelegationsRequest request,
        [FromServices] SetAgentDelegationsCommand command)
    {
        command.AgentId = agentId;
        command.Children = request.Children;
        command.ExpectedRevision = request.ExpectedRevision;
        return Ok(await Execute(command));
    }

    [HttpPost]
    public async Task<ActionResult<AgentDto>> Create(
        [FromBody] CreateAgentRequest request,
        [FromServices] CreateAgentCommand command)
    {
        command.UserName = request.UserName;
        command.DisplayName = request.DisplayName;
        command.IsAdministrator = request.IsAdministrator;
        command.Permissions = request.Permissions;
        command.Model = request.Model;
        command.Reasoning = request.Reasoning;
        return Ok(await Execute(command));
    }

    [HttpPut("{agentId:guid}")]
    public async Task<ActionResult<AgentDto>> Update(
        Guid agentId,
        [FromBody] UpdateAgentRequest request,
        [FromServices] UpdateAgentCommand command)
    {
        command.AgentId = agentId;
        command.UserName = request.UserName;
        command.DisplayName = request.DisplayName;
        command.IsAdministrator = request.IsAdministrator;
        command.Permissions = request.Permissions;
        command.Model = request.Model;
        command.Reasoning = request.Reasoning;
        return Ok(await Execute(command));
    }

    [HttpPut("{agentId:guid}/permissions")]
    public async Task<ActionResult<AgentDto>> SetPermissions(
        Guid agentId,
        [FromBody] SetAgentPermissionsRequest request,
        [FromServices] SetAgentPermissionsCommand command)
    {
        command.AgentId = agentId;
        command.IsAdministrator = request.IsAdministrator;
        command.Permissions = request.Permissions;
        return Ok(await Execute(command));
    }

    /// <summary>Deletes the agent and clears its permissions on every project.</summary>
    [HttpDelete("{agentId:guid}")]
    public async Task<IActionResult> Delete(
        Guid agentId,
        [FromServices] DeleteAgentCommand command)
    {
        command.AgentId = agentId;
        await Execute(command);
        return NoContent();
    }

    [HttpPost("{agentId:guid}/session-keys")]
    public async Task<ActionResult<SessionKeyDto>> GenerateSessionKey(
        Guid agentId,
        [FromServices] GenerateSessionKeyCommand command)
    {
        command.AgentId = agentId;
        try
        {
            return Ok(await Execute(command));
        }
        catch (UnauthorizedAccessException)
        {
            return Forbid();
        }
        catch (InvalidOperationException)
        {
            return NotFound();
        }
    }
}
