using IdentityModule.Shared;
using ProjectModule.Shared;

namespace ProjectModule.Application.Sandboxes;

/// <summary>
/// The HTTP server in a managed sandbox's container. Calls return once Codex took the request; the agent's
/// answer arrives later through its hooks.
/// </summary>
/// <exception cref="Exceptions.SandboxRefusedException">Codex cannot do it now, for example while compacting.</exception>
/// <exception cref="Exceptions.SandboxUnreachableException">The container did not answer.</exception>
public interface ISandboxServer
{
    Task<Guid> StartThread(SandboxId sandboxId, UserId agentId, CancellationToken cancellationToken);

    /// <summary>A running turn gets the text added, or is stopped first when <paramref name="interrupt"/> is set.</summary>
    Task Send(SandboxId sandboxId, UserId agentId, Guid threadId, string text, bool interrupt,
        CancellationToken cancellationToken);

    Task Stop(SandboxId sandboxId, UserId agentId, Guid threadId, CancellationToken cancellationToken);
}
