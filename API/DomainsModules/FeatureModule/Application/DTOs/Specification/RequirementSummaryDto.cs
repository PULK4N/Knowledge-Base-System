using FeatureModule.Domain.Models;

namespace FeatureModule.Application.DTOs;

/// <summary>A requirement in a list: label, type, the first line of its description and missing links.</summary>
public sealed record RequirementSummaryDto(
    Guid Id,
    string Label,
    RequirementType Type,
    string Summary,
    List<string> Warnings
)
{
    public static RequirementSummaryDto FromModel(Specification specification, Requirement requirement) =>
        new(requirement.Id.Value, SpecificationLabels.Requirement(requirement), requirement.Type,
            SpecificationLinkWarnings.FirstLine(requirement.Description),
            SpecificationLinkWarnings.ForRequirement(specification, requirement));
}
