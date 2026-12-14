using FeatureModule.Domain.Models;

namespace FeatureModule.Application.DTOs;

/// <summary>What each specification item is missing: requirement → definition of done → script.</summary>
public static class SpecificationLinkWarnings
{
    public static List<string> ForRequirement(Specification specification, Requirement requirement) =>
        specification.DefinitionsOfDone.Any(item => item.RequirementIds.Contains(requirement.Id))
            ? []
            : ["has no definition of done"];

    public static List<string> ForDefinitionOfDone(Specification specification, DefinitionOfDone definitionOfDone) =>
        new[]
        {
            definitionOfDone.RequirementIds.Count == 0 ? "fulfils no requirement" : null,
            specification.Scripts.Any(item => item.DefinitionOfDoneIds.Contains(definitionOfDone.Id))
                ? null
                : "has no script"
        }.OfType<string>().ToList();

    public static List<string> ForScript(Script script) =>
        script.DefinitionOfDoneIds.Count == 0 ? ["confirms no definition of done"] : [];

    /// <summary>The first nonblank line, so a list stays short.</summary>
    public static string FirstLine(string text) =>
        text.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).FirstOrDefault()
        ?? string.Empty;
}
