using FeatureModule.Domain;

namespace FeatureModule.Persistence;

internal sealed record FeatureSummaryUpdate(
    FeatureStateData State,
    DateTime UpdatedAt
);
