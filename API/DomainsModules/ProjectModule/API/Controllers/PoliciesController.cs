using System.ComponentModel.DataAnnotations;
using ActionModule.API;
using ActionModule.Shared;
using Microsoft.AspNetCore.Mvc;
using ProjectModule.Application.Models;
using ProjectModule.Application.Queries;

namespace ProjectModule.API.Controllers;

[ApiController]
[Route("api/policies")]
public sealed class PoliciesController(
    IExecutorProvider executorProvider
) : ActionController(executorProvider)
{
    [HttpGet]
    public async Task<ActionResult<GetPoliciesByRepositoryResult>> GetByRepository(
        [FromQuery] string? repositoryPath,
        [FromQuery, Required] string agentFamily,
        [FromServices] GetPoliciesByRepositoryQuery query
    )
    {
        if (string.IsNullOrWhiteSpace(repositoryPath) && (await GetExecutor()).SandboxSession is null)
            return BadRequest("A repository path is required outside managed sandboxes.");

        query.RepositoryPath = repositoryPath ?? string.Empty;
        query.AgentFamily = agentFamily;

        var result = await Execute(query);

        return result.Status
            == GetPoliciesByRepositoryResult.AgentFamilyNotFoundStatus
            ? BadRequest(result)
            : Ok(result);
    }
}
