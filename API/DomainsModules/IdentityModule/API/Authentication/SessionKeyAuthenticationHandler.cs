using ActionModule.Shared.Models;
using EventSourcing.Shared.Models;
using ProjectModule.Shared;
using System.Security.Claims;
using System.Text.Encodings.Web;
using IdentityModule.Application.Executors;
using IdentityModule.Application.SessionKeys;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace IdentityModule.API.Authentication;

/// <summary>
/// Turns a session key into <see cref="Microsoft.AspNetCore.Http.HttpContext.User"/>. Recheck the account
/// and managed sandbox on each request so removal or reassignment invalidates issued keys.
/// </summary>
public sealed class SessionKeyAuthenticationHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder,
    SessionKeyProtector protector,
    AccountExecutorReader accounts,
    ISandboxSessionValidator sandboxes)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var sessionKey = SessionKeyAuthentication.ReadSessionKey(Request);
        if (string.IsNullOrEmpty(sessionKey))
            return AuthenticateResult.NoResult();

        if (protector.TryReadSupervisor(sessionKey, out var supervisor) && supervisor is not null)
            return await AuthenticateSupervisor(supervisor);

        if (!protector.TryUnprotect(sessionKey, out var accountId, out var session))
            return AuthenticateResult.Fail("The session key is not valid.");

        if (session is not null && !await sandboxes.IsCurrent(session, accountId))
            return AuthenticateResult.Fail("The sandbox assignment is no longer valid.");

        var executor = await accounts.Read(accountId, session);
        return executor is null
            ? AuthenticateResult.Fail("The session key's account does not exist.")
            : Authenticated(executor);
    }

    private async Task<AuthenticateResult> AuthenticateSupervisor(SandboxSession session)
    {
        var supervisorRoute = Request.Path.StartsWithSegments("/api/sandbox/messages") ||
                              Request.Path.StartsWithSegments("/api/sandboxes/supervisor");
        if (!supervisorRoute || !await sandboxes.HasSandbox(session))
            return AuthenticateResult.Fail("Invalid supervisor scope.");

        return Authenticated(new Executor
        {
            Id = EventExecutor.FromDatabaseGuid(session.SandboxId.Value),
            SandboxSession = session,
            IsSandboxSupervisor = true
        });
    }

    private AuthenticateResult Authenticated(Executor executor)
    {
        var principal = new ClaimsPrincipal(new SessionKeyIdentity(executor));
        return AuthenticateResult.Success(new AuthenticationTicket(principal, Scheme.Name));
    }
}
