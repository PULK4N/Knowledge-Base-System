using FeatureModule.Domain.Models;

namespace FeatureModule.Application.DTOs;

/// <summary>The readable labels shown for specification items, such as FR-3 and DOD-2.</summary>
public static class SpecificationLabels
{
    public static string Requirement(RequirementType type, int number) =>
        type switch
        {
            RequirementType.Business => "BR",
            RequirementType.Functional => "FR",
            RequirementType.NonFunctional => "NFR",
            RequirementType.Technical => "TR",
            _ => type.ToString()
        } + "-" + number;

    /// <summary>The external ID, or the type and number for requirements saved before the external ID was required.</summary>
    public static string Requirement(RequirementType type, int number, string externalId) =>
        string.IsNullOrWhiteSpace(externalId) ? Requirement(type, number) : externalId;

    public static string Requirement(Requirement requirement) =>
        Requirement(requirement.Type, requirement.Number, requirement.ExternalId);

    public static string DefinitionOfDone(int number) => "DOD-" + number;
}
