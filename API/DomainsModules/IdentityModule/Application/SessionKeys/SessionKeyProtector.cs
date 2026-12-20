using System.Security.Cryptography;
using Microsoft.AspNetCore.DataProtection;
using ProjectModule.Shared;

namespace IdentityModule.Application.SessionKeys;

/// <summary>
/// Reads the session keys agents send as <c>Authorization: Bearer</c>. The protected account ID and optional sandbox are
/// authenticated together by Data Protection.
/// </summary>
public sealed class SessionKeyProtector(IDataProtectionProvider provider)
{
    /// <summary>
    /// Mixed into the secret, so values made for another purpose, such as the login cookie, do not read
    /// as keys. Changing it makes every issued key unreadable.
    /// </summary>
    public const string Purpose = "KnowledgeBase.SessionKey.v1";

    private readonly IDataProtector _supervisors = provider.CreateProtector("KnowledgeBase.Supervisor.v1");

    public string ProtectSupervisor(SandboxSession session) =>
        "supervisor." + _supervisors.Protect($"{session.ProjectId.Value:D}:{session.SandboxId.Value:D}");

    public bool TryReadSupervisor(string key, out SandboxSession? session)
    {
        session = null;
        if (!key.StartsWith("supervisor.", StringComparison.Ordinal))
            return false;
        try
        {
            var parts = _supervisors.Unprotect(key["supervisor.".Length..]).Split(':');
            if (parts.Length != 2 || !Guid.TryParse(parts[0], out var project) ||
                !Guid.TryParse(parts[1], out var sandbox) || project == Guid.Empty || sandbox == Guid.Empty)
                return false;
            session = new SandboxSession(new ProjectId(project), new SandboxId(sandbox));
            return true;
        }
        catch (CryptographicException)
        {
            return false;
        }
    }

    private readonly IDataProtector _protector = provider.CreateProtector(Purpose);

    /// <summary>
    /// Makes a key for the account. Nothing is stored: the key itself carries the account ID.
    /// </summary>
    public string Protect(Guid accountId) => _protector.Protect(accountId.ToString());

    public string Protect(Guid accountId, SandboxSession session) =>
        _protector.Protect($"{accountId:D}:{session.ProjectId.Value:D}:{session.SandboxId.Value:D}");

    /// <summary>
    /// Reads the account ID inside the key. Returns <c>false</c> when the key was not made by this API, was
    /// changed, or was made for another purpose.
    /// </summary>
    public bool TryUnprotect(string sessionKey, out Guid accountId) =>
        TryUnprotect(sessionKey, out accountId, out var session) && session is null;

    public bool TryUnprotect(string sessionKey, out Guid accountId, out SandboxSession? session)
    {
        session = null;
        accountId = Guid.Empty;
        try
        {
            var parts = _protector.Unprotect(sessionKey).Split(':');
            if (parts.Length == 1)
                return Guid.TryParse(parts[0], out accountId) && accountId != Guid.Empty;

            if (parts.Length != 3
                || !Guid.TryParse(parts[0], out var agent) || agent == Guid.Empty
                || !Guid.TryParse(parts[1], out var project) || project == Guid.Empty
                || !Guid.TryParse(parts[2], out var sandbox) || sandbox == Guid.Empty)
                return false;

            accountId = agent;
            session = new SandboxSession(new ProjectId(project), new SandboxId(sandbox));
            return true;
        }
        catch (CryptographicException)
        {
            accountId = Guid.Empty;
            return false;
        }
    }
}
