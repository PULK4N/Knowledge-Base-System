using ActionModule.Shared.Models;
using EventSourcing.Core;
using EventSourcing.Persistence.Interfaces;
using EventSourcing.Shared.Models;
using PolicyModule.Application.DTOs;
using PolicyModule.Domain;
using SharedModule.Constants;

namespace PolicyModule.Application.Queries;

public sealed class GetDefaultToolsPolicyQuery(StateCalculator calculator, IEventStore store)
    : PolicyQuery<DefaultToolsPolicyDto>(calculator, store)
{
    public override Task<bool> IsAuthorized(Executor executor) => Task.FromResult(executor.IsAdministrator);

    protected override async Task<DefaultToolsPolicyDto> ExecuteInternal(Executor executor)
    {
        var id = AggregateId.FromDatabaseGuid(StateDataAggregateIds.GeneralPolicies);
        var state = await Replay<GeneralPoliciesStateData>(await GetEvents([id]), id);
        return new(state?.DefaultToolsPolicy ?? string.Empty, ScriptGroups.Variables);
    }
}
