using FeatureModule.Domain.Models;

namespace FeatureModule.Application.DTOs;

/// <summary>A definition of done in a list: label, state, the first line of its description and missing links.</summary>
public sealed record DefinitionOfDoneSummaryDto(
    Guid Id,
    string Label,
    DefinitionOfDoneState State,
    string Summary,
    List<string> Warnings
)
{
    public static DefinitionOfDoneSummaryDto FromModel(Specification specification, DefinitionOfDone definitionOfDone) =>
        new(definitionOfDone.Id.Value, SpecificationLabels.DefinitionOfDone(definitionOfDone.Number),
            definitionOfDone.State, SpecificationLinkWarnings.FirstLine(definitionOfDone.Description),
            SpecificationLinkWarnings.ForDefinitionOfDone(specification, definitionOfDone));
}
