using FeatureModule.Domain.Models;

namespace FeatureModule.Application.DTOs;

/// <summary>A script in a list: its path and missing links.</summary>
public sealed record ScriptSummaryDto(Guid Id, string Path, List<string> Warnings)
{
    public static ScriptSummaryDto FromModel(Script script) =>
        new(script.Id.Value, script.Path, SpecificationLinkWarnings.ForScript(script));
}
