using ActionModule.Shared.Models;
using EventSourcing.Core;
using EventSourcing.Persistence.Interfaces;
using EventSourcing.Shared.Models;
using IdentityModule.Shared;
using ProjectModule.Application.DTOs;
using ProjectModule.Domain;

namespace ProjectModule.Application.Queries;

/// <summary>A project's host actions, sandboxes and auto-create switch, for the administrator and <c>sandbox.write</c>.</summary>
public sealed class GetProjectSandboxConfigurationQuery(
    StateCalculator stateCalculator,
    IEventStore eventStore
) : ProjectQuery<ProjectSandboxConfigurationDto?>(stateCalculator, eventStore)
{
    public required Guid ProjectId { get; set; }

    public override Task<bool> IsAuthorized(Executor executor) =>
        Task.FromResult(executor.Has(Permissions.SandboxWrite));

    public override Task<bool> CanExecute(Executor executor) =>
        Task.FromResult(ProjectId != Guid.Empty);

    protected override async Task<ProjectSandboxConfigurationDto?> ExecuteInternal(Executor executor)
    {
        var aggregateId = AggregateId.FromDatabaseGuid(ProjectId);
        var state = await Replay<ProjectStateData>(await GetEvents([aggregateId]), aggregateId);

        return state is null || state.IsDeleted
            ? null
            : ProjectSandboxConfigurationDto.FromStateData(state);
    }
}
