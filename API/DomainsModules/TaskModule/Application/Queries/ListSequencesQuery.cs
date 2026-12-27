using ActionModule.Shared;
using ActionModule.Shared.Models;
using TaskModule.Application.DTOs;

namespace TaskModule.Application.Queries;

public sealed class ListSequencesQuery(ISequenceList sequences) : PagedQuery<SequenceSummary>
{
    public Guid? ProjectId { get; set; }
    public bool? Completed { get; set; }

    public override Task<bool> IsAuthorized(Executor executor) =>
        Task.FromResult(executor.IsAdministrator && executor.SandboxSession is null);

    protected override Task<PagedResult<SequenceSummary>> ExecuteInternal(Executor executor) =>
        sequences.Search(CreateEntityQuery(new SequenceFilters(ProjectId, Completed),
            SequenceSort.UpdatedAt, SortDirection.Descending));
}
