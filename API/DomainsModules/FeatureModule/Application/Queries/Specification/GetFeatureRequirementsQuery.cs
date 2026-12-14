using EventSourcing.Core;
using FeatureModule.Application.DTOs;
using FeatureModule.Domain.Models;

namespace FeatureModule.Application.Queries;

public sealed class GetFeatureRequirementsQuery(StateMachineHandler stateMachineHandler)
    : FeatureSpecificationItemsQuery<RequirementDto>(stateMachineHandler)
{
    protected override List<RequirementDto> Select(Specification specification) =>
        Pick(specification.Requirements, item => item.Id.Value, Ids, RequirementDto.FromModel);
}
