using EventSourcing.Shared.Models;
using Shared.Interfaces;

namespace IdentityModule.Domain.Validators;

public sealed class AccountMustNotBeDeletedValidator : IPreEventValidator
{
    public EventValidationResult Validate(object stateData, EventPayload payload)
    {
        var valid = !((AccountStateData)stateData).IsDeleted;
        return EventValidationResult.FromPayload(payload, nameof(AccountMustNotBeDeletedValidator), valid,
            valid ? null : "The account is deleted.");
    }
}
