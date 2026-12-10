using System.Text.RegularExpressions;
using EventSourcing.Shared.Models;
using ProjectModule.Domain.Events;
using Shared.Interfaces;

namespace ProjectModule.Domain.Validators;

/// <summary>Action names become part of folder names on the host, so they stay short and plain.</summary>
public sealed partial class HostActionNameValidator : IPreEventValidator
{
    public EventValidationResult Validate(object stateData, EventPayload payload)
    {
        var name = payload.EventData switch
        {
            HostActionAddedV1 data => data.Name,
            HostActionAddedV2 data => data.Name,
            HostActionUpdatedV1 data => data.Name,
            HostActionUpdatedV2 data => data.Name,
            _ => throw new InvalidCastException()
        };
        var valid = ValidName().IsMatch(name);

        return EventValidationResult.FromPayload(
            payload,
            nameof(HostActionNameValidator),
            valid,
            valid ? null : $"Host action name '{name}' must be 1 to 64 lowercase letters, digits, '_' or '-'."
        );
    }

    [GeneratedRegex("^[a-z0-9_-]{1,64}$")]
    private static partial Regex ValidName();
}
