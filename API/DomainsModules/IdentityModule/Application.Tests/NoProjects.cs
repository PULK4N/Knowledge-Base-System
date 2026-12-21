using ProjectModule.Persistence.Interfaces;

namespace IdentityModule.Application.Tests;

internal sealed class NoProjects : IPolicyProjectSummaryRepository
{
    public Task<List<PolicyProjectSummary>> List() => Task.FromResult(new List<PolicyProjectSummary>());

    public Task<PolicyProjectSummary?> GetByName(string name, CancellationToken cancellationToken = default) =>
        Task.FromResult<PolicyProjectSummary?>(null);

    public Task<PolicyProjectSummarySearchResult> Search(
        int page, int pageSize, string? search, CancellationToken cancellationToken = default) =>
        Task.FromResult(new PolicyProjectSummarySearchResult([], 0));

    public Task<List<Guid>> GetSkillIds(Guid projectId, CancellationToken cancellationToken = default) =>
        Task.FromResult(new List<Guid>());
}
