using FeatureModule.Domain.Models;

namespace FeatureModule.Application.DTOs;

public sealed record RequirementDto(
    Guid Id,
    string Label,
    RequirementType Type,
    int Number,
    string Description,
    string ExternalId,
    string Source,
    string Comment,
    ItemOriginDto? Origin
)
{
    public static RequirementDto FromModel(Requirement requirement) =>
        new(requirement.Id.Value, SpecificationLabels.Requirement(requirement),
            requirement.Type, requirement.Number, requirement.Description, requirement.ExternalId,
            requirement.Source, requirement.Comment, ItemOriginDto.FromModel(requirement.Origin));
}
