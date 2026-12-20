using System.Security.Claims;
using ActionModule.Shared.Models;

namespace IdentityModule.API.Authentication;

/// <summary>Retain the already validated executor for this request only.</summary>
internal sealed class SessionKeyIdentity : ClaimsIdentity
{
    public Executor Executor { get; }

    public SessionKeyIdentity(Executor executor) : base(SessionKeyAuthentication.Scheme)
    {
        Executor = executor;
        AddClaim(executor.IsSandboxSupervisor
            ? new Claim(IdentityAuthentication.SupervisorClaim, bool.TrueString)
            : new Claim(IdentityAuthentication.AccountIdClaim, executor.Id.Value.ToString()));

        if (executor.SandboxSession is { } session)
        {
            AddClaim(new Claim(IdentityAuthentication.ProjectIdClaim, session.ProjectId.Value.ToString()));
            AddClaim(new Claim(IdentityAuthentication.SandboxIdClaim, session.SandboxId.Value.ToString()));
        }
    }
}
