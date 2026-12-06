using EventSourcing.Shared.Models;
using SandboxModule.Shared;
using Shared.Interfaces;

namespace SandboxModule.Domain.Validators;

public sealed class HostActionRequestMustBeRequestedValidator : IPreEventValidator
{
    public EventValidationResult Validate(object stateData, EventPayload payload)
    {
        var request = (HostActionRequestStateData)stateData;
        var valid = request.IsCreated && request.Status == HostActionRequestStatus.Requested;

        return EventValidationResult.FromPayload(
            payload,
            nameof(HostActionRequestMustBeRequestedValidator),
            valid,
            valid
                ? null
                : request.IsCreated
                    ? $"The host action request is {request.Status.ToString().ToLowerInvariant()}, not requested."
                    : "The host action request does not exist."
        );
    }
}
