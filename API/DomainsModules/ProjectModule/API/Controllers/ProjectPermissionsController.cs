using ActionModule.API;
using ActionModule.Shared;
using Microsoft.AspNetCore.Mvc;
using ProjectModule.API.Requests;
using ProjectModule.Application.Commands;
using ProjectModule.Application.DTOs;
using ProjectModule.Application.Models;
using ProjectModule.Application.Queries;

namespace ProjectModule.API.Controllers;

/// <summary>A project's own permissions and the agents granted them; administrator only.</summary>
[ApiController]
[Route("api/projects/{projectId:guid}/permissions")]
public sealed class ProjectPermissionsController(
    IExecutorProvider executorProvider
) : ActionController(executorProvider)
{
    [HttpGet]
    public async Task<ActionResult<ProjectPermissionsDto>> Get(
        Guid projectId,
        [FromServices] GetProjectPermissionsQuery query
    )
    {
        query.ProjectId = projectId;
        var permissions = await Execute(query);

        return permissions is null ? NotFound() : Ok(permissions);
    }

    [HttpPost]
    public async Task<ActionResult<ProjectPermissionAddedCommandResult>> Add(
        Guid projectId,
        [FromBody] AddProjectPermissionRequest request,
        [FromServices] AddProjectPermissionCommand command
    )
    {
        command.ProjectId = projectId;
        command.Key = request.Key;
        return Ok((ProjectPermissionAddedCommandResult)await Execute(command));
    }

    [HttpDelete("{permissionId:guid}")]
    public async Task<IActionResult> Remove(
        Guid projectId,
        Guid permissionId,
        [FromServices] RemoveProjectPermissionCommand command
    )
    {
        command.ProjectId = projectId;
        command.PermissionId = permissionId;
        await Execute(command);
        return NoContent();
    }

    [HttpPut("users/{userId:guid}")]
    public async Task<IActionResult> SetUserPermissions(
        Guid projectId,
        Guid userId,
        [FromBody] SetProjectUserPermissionsRequest request,
        [FromServices] SetProjectUserPermissionsCommand command
    )
    {
        command.ProjectId = projectId;
        command.UserId = userId;
        command.PermissionIds = request.PermissionIds ?? [];
        await Execute(command);
        return NoContent();
    }
}
