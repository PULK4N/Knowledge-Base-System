using System.Linq.Expressions;
using ActionModule.Persistence;
using ActionModule.Shared.Models;
using TaskModule.Application.DTOs;
using TaskModule.Application.Queries;

namespace TaskModule.Persistence;

public sealed class SequenceQueryProfile : IEntityQueryProfile<SequenceEntry, SequenceFilters, SequenceSort, SequenceSummary>
{
    public IQueryable<SequenceEntry> ApplyFilters(IQueryable<SequenceEntry> query, SequenceFilters filters)
    {
        if (filters.ProjectId is { } projectId)
            query = query.Where(entry => entry.ProjectId == projectId);
        if (filters.Completed is { } completed)
            query = query.Where(entry => entry.IsCompleted == completed);
        return query;
    }

    public IQueryable<SequenceEntry> ApplySearch(IQueryable<SequenceEntry> query, string? search) =>
        search is null ? query : query.Where(entry => entry.Name.ToLower().Contains(search.ToLower()));

    public IOrderedQueryable<SequenceEntry> ApplySort(IQueryable<SequenceEntry> query, SortRequest<SequenceSort> sort) =>
        (sort.Direction == SortDirection.Descending
            ? query.OrderByDescending(entry => entry.UpdatedAt)
            : query.OrderBy(entry => entry.UpdatedAt))
        .ThenBy(entry => entry.Name).ThenBy(entry => entry.Id);

    public Expression<Func<SequenceEntry, SequenceSummary>> Projection =>
        entry => new SequenceSummary(entry.Id, entry.ProjectId, entry.Name, entry.CurrentStepNumber,
            entry.StepCount, entry.IsCompleted, entry.IsFailed, entry.CreatedAt, entry.UpdatedAt);
}
