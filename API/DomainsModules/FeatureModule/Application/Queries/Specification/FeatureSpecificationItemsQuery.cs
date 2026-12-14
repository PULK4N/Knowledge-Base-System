using EventSourcing.Core;

namespace FeatureModule.Application.Queries;

/// <summary>A <see cref="FeatureSpecificationQuery{TItem}"/> for chosen items, in the order of <see cref="Ids"/>.</summary>
public abstract class FeatureSpecificationItemsQuery<TItem>(StateMachineHandler stateMachineHandler)
    : FeatureSpecificationQuery<TItem>(stateMachineHandler)
{
    public List<Guid> Ids { get; set; } = [];

    protected static List<TResult> Pick<TModel, TResult>(
        IEnumerable<TModel> items,
        Func<TModel, Guid> id,
        List<Guid> ids,
        Func<TModel, TResult> map
    )
    {
        var byId = items.ToDictionary(id);
        return ids.Distinct().Where(byId.ContainsKey).Select(value => map(byId[value])).ToList();
    }
}
