using ActionModule.API;
using ActionModule.Shared;
using Microsoft.AspNetCore.Mvc;
using ProjectModule.API.Requests;
using ProjectModule.Application.Commands;
using ProjectModule.Application.DTOs;
using ProjectModule.Application.Models;
using ProjectModule.Application.Queries;

namespace ProjectModule.API.Controllers;

/// <summary>A project's host actions, sandboxes and auto-create switch; administrator only.</summary>
[ApiController]
[Route("api/projects/{projectId:guid}/sandboxes")]
public sealed class ProjectSandboxController(
    IExecutorProvider executorProvider
) : ActionController(executorProvider)
{
    private const string Legacy = "~/api/projects/{projectId:guid}/sandbox";

    [HttpGet]
    [HttpGet(Legacy)]
    public async Task<ActionResult<ProjectSandboxConfigurationDto>> Get(
        Guid projectId,
        [FromServices] GetProjectSandboxConfigurationQuery query
    )
    {
        query.ProjectId = projectId;
        var configuration = await Execute(query);

        return configuration is null ? NotFound() : Ok(configuration);
    }

    [HttpPost("configuration")]
    public async Task<IActionResult> CreateConfiguration(
        Guid projectId,
        [FromBody] CreateSandboxConfigurationRequest request,
        [FromServices] CreateSandboxConfigurationCommand command)
    {
        command.ProjectId = projectId;
        command.CoordinatorAgentId = request.CoordinatorAgentId;
        command.UseUserOrigin();
        await Execute(command);
        return NoContent();
    }

    [HttpPost("~/api/sandboxes/migrations/reset-legacy")]
    public async Task<IActionResult> ResetLegacy([FromServices] ResetLegacySandboxesCommand command) =>
        Ok(new { resetProjects = await Execute(command) });

    [HttpPut("auto-create")]
    [HttpPut(Legacy + "/auto-create")]
    public async Task<IActionResult> SetAutoCreate(
        Guid projectId,
        [FromBody] SetSandboxAutoCreateRequest request,
        [FromServices] SetSandboxAutoCreateCommand command
    )
    {
        command.ProjectId = projectId;
        command.Enabled = request.Enabled;
        command.UseUserOrigin();
        await Execute(command);
        return NoContent();
    }

    [HttpPost("actions")]
    [HttpPost(Legacy + "/actions")]
    public async Task<ActionResult<HostActionAddedCommandResult>> AddAction(
        Guid projectId,
        [FromBody] HostActionRequest request,
        [FromServices] AddHostActionCommand command
    )
    {
        Map(command, projectId, request);
        command.UseUserOrigin();
        return Ok((HostActionAddedCommandResult)await Execute(command));
    }

    [HttpPut("actions/{actionId:guid}")]
    [HttpPut(Legacy + "/actions/{actionId:guid}")]
    public async Task<IActionResult> UpdateAction(
        Guid projectId,
        Guid actionId,
        [FromBody] HostActionRequest request,
        [FromServices] UpdateHostActionCommand command
    )
    {
        Map(command, projectId, request);
        command.ActionId = actionId;
        command.UseUserOrigin();
        await Execute(command);
        return NoContent();
    }

    [HttpDelete("actions/{actionId:guid}")]
    [HttpDelete(Legacy + "/actions/{actionId:guid}")]
    public async Task<IActionResult> RemoveAction(
        Guid projectId,
        Guid actionId,
        [FromServices] RemoveHostActionCommand command
    )
    {
        command.ProjectId = projectId;
        command.ActionId = actionId;
        command.UseUserOrigin();
        await Execute(command);
        return NoContent();
    }

    [HttpPost]
    [HttpPost(Legacy + "/sandboxes")]
    public async Task<ActionResult<SandboxAddedCommandResult>> AddSandbox(
        Guid projectId,
        [FromBody] SandboxRequest request,
        [FromServices] AddSandboxCommand command
    )
    {
        Map(command, projectId, request);
        command.UseUserOrigin();
        return Ok((SandboxAddedCommandResult)await Execute(command));
    }

    [HttpPut("{sandboxId:guid}")]
    [HttpPut(Legacy + "/sandboxes/{sandboxId:guid}")]
    public async Task<IActionResult> UpdateSandbox(
        Guid projectId,
        Guid sandboxId,
        [FromBody] SandboxRequest request,
        [FromServices] UpdateSandboxCommand command
    )
    {
        Map(command, projectId, request);
        command.SandboxId = sandboxId;
        command.UseUserOrigin();
        await Execute(command);
        return NoContent();
    }

    [HttpDelete("{sandboxId:guid}")]
    [HttpDelete(Legacy + "/sandboxes/{sandboxId:guid}")]
    public async Task<IActionResult> RemoveSandbox(
        Guid projectId,
        Guid sandboxId,
        [FromServices] RemoveSandboxCommand command
    )
    {
        command.ProjectId = projectId;
        command.SandboxId = sandboxId;
        command.UseUserOrigin();
        await Execute(command);
        return NoContent();
    }

    private static void Map(HostActionDefinitionCommand command, Guid projectId, HostActionRequest request)
    {
        command.ProjectId = projectId;
        command.Name = request.Name;
        command.Description = request.Description ?? string.Empty;
        command.ArgsSchema = string.IsNullOrWhiteSpace(request.ArgsSchema) ? "{\"type\":\"object\"}" : request.ArgsSchema;
        command.LuaScript = request.LuaScript;
        command.PermissionId = request.PermissionId;
        command.Weight = request.Weight;
        command.TimeoutMinutes = request.TimeoutMinutes;
        command.TimeoutSeconds = request.TimeoutSeconds;
        command.AutoCompact = request.AutoCompact;
        command.Interrupt = request.Interrupt;
        command.ToolResponse = request.ToolResponse ?? string.Empty;
        command.ResultMessage = request.ResultMessage ?? string.Empty;
    }

    private static void Map(SandboxDefinitionCommand command, Guid projectId, SandboxRequest request)
    {
        command.ProjectId = projectId;
        command.AgentId = request.AgentId;
        command.AgentCli = request.AgentCli;
        command.RepositoryPath = request.RepositoryPath;
    }
}
