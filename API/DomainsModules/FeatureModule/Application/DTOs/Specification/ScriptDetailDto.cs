using FeatureModule.Domain.Models;

namespace FeatureModule.Application.DTOs;

/// <summary>A whole script: links, origin, and its saved code, null when it has no snapshot.</summary>
public sealed record ScriptDetailDto(
    Guid Id,
    string Path,
    List<Guid> DefinitionOfDoneIds,
    string? SnapshotContent,
    DateTime? SnapshotUpdatedAt,
    ItemOriginDto? Origin
)
{
    public static ScriptDetailDto FromModel(Script script) =>
        new(script.Id.Value, script.Path, script.DefinitionOfDoneIds.Select(id => id.Value).ToList(),
            script.Snapshot?.Content, script.Snapshot?.UpdatedAt, ItemOriginDto.FromModel(script.Origin));
}
