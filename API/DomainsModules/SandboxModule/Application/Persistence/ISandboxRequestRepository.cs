using SandboxModule.Application.DTOs;

namespace SandboxModule.Application.Persistence;

public interface ISandboxRequestRepository
{
    /// <summary>Requests not completed yet in these repositories, oldest first; claimed ones included.</summary>
    Task<List<HostActionRequestDto>> ListOpen(
        IReadOnlyCollection<string> repositoryPaths,
        CancellationToken cancellationToken = default
    );
}
