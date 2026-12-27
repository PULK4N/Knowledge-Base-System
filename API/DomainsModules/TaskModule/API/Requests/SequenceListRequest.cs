using ActionModule.Shared.Models;

namespace TaskModule.API.Requests;

public sealed record SequenceListRequest : PagedSearchRequest
{
    public Guid? ProjectId { get; init; }
    public bool? Completed { get; init; }
}
