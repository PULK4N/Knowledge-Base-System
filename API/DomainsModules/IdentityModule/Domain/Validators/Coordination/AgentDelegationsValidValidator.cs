using EventSourcing.Shared.Models;
using IdentityModule.Domain.Events;
using Shared.Interfaces;

namespace IdentityModule.Domain.Validators;

public sealed class AgentDelegationsValidValidator : IPreEventValidator
{
    public EventValidationResult Validate(object stateData, EventPayload payload)
    {
        var graph = (AgentCoordinationStateData)stateData;
        var change = (AgentDelegationsSetV1)payload.EventData;
        string? reason = null;
        if (graph.Revision != change.ExpectedRevision)
            reason = "The agent hierarchy changed. Reload it before saving.";
        else if (change.AgentId.Value == Guid.Empty || change.Children.IsDefault ||
                 change.Children.Any(child => child.Value == Guid.Empty))
            reason = "Choose valid agents.";
        else if (change.Children.Distinct().Count() != change.Children.Length)
            reason = "Choose each child only once.";
        else if (change.Children.Any(child => graph.ReachableFrom(child).Contains(change.AgentId)))
            reason = "An agent cannot delegate to itself or one of its ancestors.";

        return EventValidationResult.FromPayload(payload, nameof(AgentDelegationsValidValidator),
            reason is null, reason);
    }
}
