using EventSourcing.Core;
using FeatureModule.Application.DTOs;
using FeatureModule.Domain.Models;

namespace FeatureModule.Application.Queries;

public sealed class GetFeatureDefinitionsOfDoneQuery(StateMachineHandler stateMachineHandler)
    : FeatureSpecificationItemsQuery<DefinitionOfDoneDto>(stateMachineHandler)
{
    protected override List<DefinitionOfDoneDto> Select(Specification specification) =>
        Pick(specification.DefinitionsOfDone, item => item.Id.Value, Ids, DefinitionOfDoneDto.FromModel);
}
