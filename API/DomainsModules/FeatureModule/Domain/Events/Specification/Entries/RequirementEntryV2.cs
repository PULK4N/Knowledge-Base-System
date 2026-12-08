using FeatureModule.Domain.Models;

namespace FeatureModule.Domain.Events;

/// <summary>A requirement's values with its comment; Number is assigned by the command.</summary>
public sealed record RequirementEntryV2(
    RequirementId Id,
    RequirementType Type,
    int Number,
    string Description,
    string ExternalId,
    string Source,
    string Comment
);
