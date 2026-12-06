using ActionModule.Shared.Models;
using EventSourcing.Core;
using EventSourcing.Persistence.Interfaces;
using EventSourcing.Shared.Models;
using ProjectModule.Application.DTOs;
using ProjectModule.Domain;

namespace ProjectModule.Application.Queries;

/// <summary>The project's permissions and which agent has which; only the administrator may read them.</summary>
public sealed class GetProjectPermissionsQuery(
    StateCalculator stateCalculator,
    IEventStore eventStore
) : ProjectQuery<ProjectPermissionsDto?>(stateCalculator, eventStore)
{
    public required Guid ProjectId { get; set; }

    public override Task<bool> IsAuthorized(Executor executor) =>
        Task.FromResult(executor.IsAdministrator);

    public override Task<bool> CanExecute(Executor executor) =>
        Task.FromResult(ProjectId != Guid.Empty);

    protected override async Task<ProjectPermissionsDto?> ExecuteInternal(Executor executor)
    {
        var aggregateId = AggregateId.FromDatabaseGuid(ProjectId);
        var state = await Replay<ProjectStateData>(await GetEvents([aggregateId]), aggregateId);

        return state is null || state.IsDeleted
            ? null
            : ProjectPermissionsDto.FromStateData(state);
    }
}
