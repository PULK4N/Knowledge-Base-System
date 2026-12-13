using EventSourcing.Shared.Interfaces;
using EventSourcing.Shared.Models;
using FeatureModule.Domain;

namespace FeatureModule.Persistence;

public sealed class FeatureSummaryProjector(
    FeatureSummaryRepository repository
) : IProjector
{
    public Task Update(List<StateInfo> stateInfos) =>
        repository.Write(
            stateInfos
                .Where(info => info.StateData is FeatureStateData)
                .Select(info => new FeatureSummaryUpdate(
                    (FeatureStateData)info.StateData,
                    info.LastUpdateTimestamp
                ))
                .ToList()
        );
}
