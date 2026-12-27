using ActionModule.Shared.Models;
using TaskModule.Application.DTOs;

namespace TaskModule.Application.Queries;

public interface ISequenceList
{
    Task<PagedResult<SequenceSummary>> Search(EntityQuery<SequenceFilters, SequenceSort> request);
}
