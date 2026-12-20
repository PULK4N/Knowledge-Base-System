using ProjectModule.Shared;
using ActionModule.Shared;
using ActionModule.Shared.Models;
using IdentityModule.API.Authentication;
using IdentityModule.Application;
using IdentityModule.Application.Executors;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;

namespace IdentityModule.API.Executors;

/// <summary>
/// Gives each request the executor of the account its login cookie or session key names. A request
/// without a valid login gets <paramref name="anonymous"/>'s executor, which has no administrator flag or
/// permissions; with authentication disabled it runs as the administrator instead.
/// </summary>
public sealed class AccountExecutorProvider(
    IHttpContextAccessor httpContextAccessor,
    AccountExecutorReader reader,
    TemporaryExecutorProvider anonymous,
    IOptions<IdentityAuthenticationSettings> settings)
    : IExecutorProvider
{
    public async Task<Executor> GetExecutor()
    {
        var user = httpContextAccessor.HttpContext?.User;
        var accountId = user?.FindFirst(IdentityAuthentication.AccountIdClaim)?.Value;
        var project = user?.FindFirst(IdentityAuthentication.ProjectIdClaim)?.Value;
        var sandbox = user?.FindFirst(IdentityAuthentication.SandboxIdClaim)?.Value;
        SandboxSession? session = null;
        if (project is not null || sandbox is not null)
        {
            if (!Guid.TryParse(project, out var projectId) || projectId == Guid.Empty
                || !Guid.TryParse(sandbox, out var sandboxId) || sandboxId == Guid.Empty)
                throw new UnauthorizedAccessException("Incomplete sandbox claims.");

            session = new SandboxSession(new ProjectId(projectId), new SandboxId(sandboxId));
        }

        if (Guid.TryParse(accountId, out var id) && await reader.Read(id, session) is { } executor)
            return executor;

        if (!settings.Value.Enabled && await reader.Read(IdentityDefaults.AdministratorId.Value) is { } administrator)
            return administrator;

        return await anonymous.GetExecutor();
    }
}
