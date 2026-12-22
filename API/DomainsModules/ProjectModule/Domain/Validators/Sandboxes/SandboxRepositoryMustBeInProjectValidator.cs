using EventSourcing.Shared.Models;
using ProjectModule.Domain.Events;
using Shared.Interfaces;

namespace ProjectModule.Domain.Validators;

public sealed class SandboxRepositoryMustBeInProjectValidator : IPreEventValidator
{
    public EventValidationResult Validate(object stateData, EventPayload payload)
    {
        var path = payload.EventData switch
        {
            SandboxAddedV1 data => data.RepositoryPath,
            SandboxAddedV2 data => data.RepositoryPath,
            SandboxUpdatedV1 data => data.RepositoryPath,
            SandboxUpdatedV2 data => data.RepositoryPath,
            _ => throw new InvalidCastException()
        };
        var registered = ((ProjectStateData)stateData).RepositoryPaths.Contains(path);

        return EventValidationResult.FromPayload(
            payload,
            nameof(SandboxRepositoryMustBeInProjectValidator),
            registered,
            registered ? null : $"'{path}' is not one of the project's repository paths."
        );
    }
}
