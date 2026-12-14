using EventSourcing.Core;
using FeatureModule.Application.DTOs;
using FeatureModule.Domain.Models;

namespace FeatureModule.Application.Queries;

public sealed class GetFeatureScriptsQuery(StateMachineHandler stateMachineHandler)
    : FeatureSpecificationItemsQuery<ScriptDetailDto>(stateMachineHandler)
{
    protected override List<ScriptDetailDto> Select(Specification specification) =>
        Pick(specification.Scripts, item => item.Id.Value, Ids, ScriptDetailDto.FromModel);
}
