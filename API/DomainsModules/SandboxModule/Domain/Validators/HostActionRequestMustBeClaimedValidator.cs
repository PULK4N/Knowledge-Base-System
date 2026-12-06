using EventSourcing.Shared.Models;
using SandboxModule.Shared;
using Shared.Interfaces;

namespace SandboxModule.Domain.Validators;

public sealed class HostActionRequestMustBeClaimedValidator : IPreEventValidator
{
    public EventValidationResult Validate(object stateData, EventPayload payload)
    {
        var request = (HostActionRequestStateData)stateData;
        var valid = request.IsCreated && request.Status == HostActionRequestStatus.Claimed;

        return EventValidationResult.FromPayload(
            payload,
            nameof(HostActionRequestMustBeClaimedValidator),
            valid,
            valid
                ? null
                : request.IsCreated
                    ? $"The host action request is {request.Status.ToString().ToLowerInvariant()}, not claimed."
                    : "The host action request does not exist."
        );
    }
}
