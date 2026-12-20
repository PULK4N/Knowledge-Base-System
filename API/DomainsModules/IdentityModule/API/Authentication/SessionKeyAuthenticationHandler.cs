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

        if (!protector.TryUnprotect(sessionKey, out var accountId, out var session))
            return AuthenticateResult.Fail("The session key is not valid.");

        if (await accounts.Read(accountId) is null)
            return AuthenticateResult.Fail("The session key's account does not exist.");

        var identity = new ClaimsIdentity(
            [new Claim(IdentityAuthentication.AccountIdClaim, accountId.ToString())], Scheme.Name);
        if (session is not null)
        {
            if (!await sandboxes.IsCurrent(session, accountId))
                return AuthenticateResult.Fail("The sandbox assignment is no longer valid.");

            identity.AddClaim(new Claim(IdentityAuthentication.ProjectIdClaim, session.ProjectId.Value.ToString()));
            identity.AddClaim(new Claim(IdentityAuthentication.SandboxIdClaim, session.SandboxId.Value.ToString()));
        }

        return AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), Scheme.Name));
    }
}
