using EventSourcing.Core;
using FeatureModule.Application.DTOs;
using FeatureModule.Domain.Models;

namespace FeatureModule.Application.Queries;

public sealed class ListFeatureRequirementsQuery(StateMachineHandler stateMachineHandler)
    : FeatureSpecificationQuery<RequirementSummaryDto>(stateMachineHandler)
{
    protected override List<RequirementSummaryDto> Select(Specification specification) =>
        specification.Requirements
            .OrderBy(item => item.Type).ThenBy(item => item.Number)
            .Select(item => RequirementSummaryDto.FromModel(specification, item))
            .ToList();
}
