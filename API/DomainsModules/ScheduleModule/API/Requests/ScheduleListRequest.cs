using ActionModule.Shared.Models;
using ScheduleModule.Domain;

namespace ScheduleModule.API.Requests;

public sealed record ScheduleListRequest : PagedSearchRequest
{
    public Guid? ProjectId { get; init; }
    public ScheduleStatus? Status { get; init; }
}
