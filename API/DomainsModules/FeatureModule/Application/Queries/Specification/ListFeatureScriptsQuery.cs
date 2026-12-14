using EventSourcing.Core;
using FeatureModule.Application.DTOs;
using FeatureModule.Domain.Models;

namespace FeatureModule.Application.Queries;

public sealed class ListFeatureScriptsQuery(StateMachineHandler stateMachineHandler)
    : FeatureSpecificationQuery<ScriptSummaryDto>(stateMachineHandler)
{
    protected override List<ScriptSummaryDto> Select(Specification specification) =>
        specification.Scripts.Select(ScriptSummaryDto.FromModel).ToList();
}
