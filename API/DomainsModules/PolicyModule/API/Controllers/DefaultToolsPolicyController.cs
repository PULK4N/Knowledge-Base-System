using EventSourcing.Shared.Exceptions;
using ActionModule.API;
using ActionModule.Shared;
using Microsoft.AspNetCore.Mvc;
using PolicyModule.API.Requests;
using PolicyModule.Application.Commands;
using PolicyModule.Application.DTOs;
using PolicyModule.Application.Queries;

namespace PolicyModule.API.Controllers;

[ApiController]
[Route("api/settings/default-tools-policy")]
public sealed class DefaultToolsPolicyController(IExecutorProvider executorProvider)
    : ActionController(executorProvider)
{
    [HttpGet]
    public async Task<ActionResult<DefaultToolsPolicyDto>> Get(
        [FromServices] GetDefaultToolsPolicyQuery query
    ) => Ok(await Execute(query));

    [HttpPost]
    public async Task<ActionResult<DefaultToolsPolicyDto>> Update(
        [FromBody] UpdateDefaultToolsPolicyRequest request,
        [FromServices] UpdateDefaultToolsPolicyCommand command,
        [FromServices] GetDefaultToolsPolicyQuery query
    )
    {
        command.Template = request.Template;
        try
        {
            await Execute(command);
        }
        catch (EventValidationException error)
        {
            return BadRequest(string.Join("\n", error.ValidationResults.Select(item => $"Reason: {item.FailureReason}")));
        }
        return Ok(await Execute(query));
    }
}
