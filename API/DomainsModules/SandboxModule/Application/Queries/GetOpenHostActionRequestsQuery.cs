using ActionModule.Shared;
using ActionModule.Shared.Models;
using SandboxModule.Application.DTOs;
using SandboxModule.Application.Persistence;

namespace SandboxModule.Application.Queries;

/// <summary>The runner's work list: requests not completed yet in the repositories it serves.</summary>
public sealed class GetOpenHostActionRequestsQuery(ISandboxRequestRepository repository)
    : Query<List<HostActionRequestDto>>
{
    public List<string> RepositoryPaths { get; set; } = [];

    public override Task<bool> IsAuthorized(Executor executor) =>
        Task.FromResult(executor.IsAdministrator);

    protected override Task<List<HostActionRequestDto>> ExecuteInternal(Executor executor) =>
        repository.ListOpen(RepositoryPaths.Where(path => !string.IsNullOrWhiteSpace(path)).ToList());
}
