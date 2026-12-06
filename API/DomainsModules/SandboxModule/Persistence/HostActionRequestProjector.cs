using EventSourcing.Shared.Interfaces;
using EventSourcing.Shared.Models;
using SandboxModule.Domain;

namespace SandboxModule.Persistence;

public sealed class HostActionRequestProjector(SandboxRequestRepository repository) : IProjector
{
    public Task Update(List<StateInfo> stateInfos) =>
        repository.Write(stateInfos
            .Where(stateInfo => stateInfo.StateData is HostActionRequestStateData)
            .Select(stateInfo => new HostActionRequestUpdate(
                (HostActionRequestStateData)stateInfo.StateData, stateInfo.CurrentOrderNumber))
            .ToList());
}

internal sealed record HostActionRequestUpdate(HostActionRequestStateData Request, long OrderNumber);
