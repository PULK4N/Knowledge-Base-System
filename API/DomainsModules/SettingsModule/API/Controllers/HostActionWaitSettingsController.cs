using ActionModule.API;
using ActionModule.Shared;
using Microsoft.AspNetCore.Mvc;
using SettingsModule.API.Requests;
using SettingsModule.Application.Commands;
using SettingsModule.Application.DTOs;
using SettingsModule.Application.Queries;

namespace SettingsModule.API.Controllers;

[ApiController]
[Route("api/settings/host-action-wait")]
public sealed class HostActionWaitSettingsController(IExecutorProvider executorProvider)
    : ActionController(executorProvider)
{
    [HttpGet]
    public async Task<ActionResult<HostActionWaitSettingsDto>> Get(
        [FromServices] GetHostActionWaitSettingsQuery query)
    {
        var settings = await Execute(query);
        return settings is null ? NotFound() : Ok(settings);
    }

    [HttpPost]
    public async Task<ActionResult<HostActionWaitSettingsDto>> Update(
        [FromBody] UpdateHostActionWaitSettingsRequest request,
        [FromServices] UpdateHostActionWaitSettingsCommand command)
    {
        command.DefaultWaitMinutes = request.DefaultWaitMinutes;
        return Ok(await Execute(command));
    }
}
