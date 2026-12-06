using EventSourcing.Shared.Models;
using ProjectModule.Domain.Events;
using Shared.Interfaces;

namespace ProjectModule.Domain.Validators;

public sealed class ProjectPermissionKeyRequiredValidator : IPreEventValidator
{
    public EventValidationResult Validate(object stateData, EventPayload payload)
    {
        var key = payload.EventData switch
        {
            ProjectPermissionAddedV1 data => data.Key,
            _ => throw new InvalidCastException()
        };
        var valid = !string.IsNullOrWhiteSpace(key);

        return EventValidationResult.FromPayload(
            payload,
            nameof(ProjectPermissionKeyRequiredValidator),
            valid,
            valid ? null : "A project permission needs a key."
        );
    }
}
