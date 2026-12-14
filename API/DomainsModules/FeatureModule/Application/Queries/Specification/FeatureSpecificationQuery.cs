using ActionModule.Shared;
using ActionModule.Shared.Models;
using EventSourcing.Core;
using EventSourcing.Shared.Models;
using FeatureModule.Domain;
using FeatureModule.Domain.Models;

namespace FeatureModule.Application.Queries;

/// <summary>
/// Reads items of one specification: the plan's when <see cref="PlanId"/> is set, otherwise the
/// feature's. An unknown feature or plan gives an empty list.
/// </summary>
public abstract class FeatureSpecificationQuery<TItem>(StateMachineHandler stateMachineHandler)
    : Query<List<TItem>>
{
    public Guid FeatureId { get; set; }

    public Guid? PlanId { get; set; }

    public override Task<bool> IsAuthorized(Executor executor) => Task.FromResult(true);

    public override Task<bool> CanExecute(Executor executor) => Task.FromResult(FeatureId != Guid.Empty);

    protected override async Task<List<TItem>> ExecuteInternal(Executor executor)
    {
        var stateInfo = await stateMachineHandler.GetByAggregateId(AggregateId.FromDatabaseGuid(FeatureId));
        var planId = PlanId is { } id && id != Guid.Empty ? FeaturePlanId.FromDatabaseGuid(id) : (FeaturePlanId?)null;
        var specification = (stateInfo?.StateData as FeatureStateData)?.FindSpecification(planId);
        return specification is null ? [] : Select(specification);
    }

    protected abstract List<TItem> Select(Specification specification);
}
