using EventSourcing.Core;
using FeatureModule.Application.DTOs;
using FeatureModule.Domain.Models;

namespace FeatureModule.Application.Queries;

public sealed class ListFeatureDefinitionsOfDoneQuery(StateMachineHandler stateMachineHandler)
    : FeatureSpecificationQuery<DefinitionOfDoneSummaryDto>(stateMachineHandler)
{
    protected override List<DefinitionOfDoneSummaryDto> Select(Specification specification) =>
        specification.DefinitionsOfDone
            .OrderBy(item => item.Number)
            .Select(item => DefinitionOfDoneSummaryDto.FromModel(specification, item))
            .ToList();
}
