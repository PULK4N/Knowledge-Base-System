using EventSourcing.Core.Interfaces;
using EventSourcing.Core.Models;
using EventSourcing.Shared.Interfaces;
using EventSourcing.Shared.Models;
using SharedModule.DistributedMessaging.Projections;

namespace OutboxProcessingModule.Application;

/// <summary>
/// Reproduces the projector selection <see cref="EventSourcing.Core.ProjectionOutbox"/>
/// performs, at consume time. Selection comes from YAML rather than the message,
/// so a redelivery after a definition fix picks up the corrected set.
/// </summary>
public sealed class ProjectionSelector(
    IStateMachineDefinitionProvider _definitions,
    ProjectorRegistry _projectors
)
{
    public List<string> SelectNames(EventExecutionInfo info) =>
        SelectNames(_definitions.Get(info.StateMachineId), info.EventName);

    public static List<string> SelectNames(StateMachineDefinition definition, string eventName)
    {
        definition.Events.TryGetValue(eventName, out var eventDefinition);

        return definition.Projections
            .Concat(eventDefinition?.Projections ?? [ ])
            .Distinct(StringComparer.Ordinal)
            .ToList();
    }

    public List<IProjector> Select(EventExecutionInfo info) =>
        SelectNames(info).Select(_projectors.GetRequired).ToList();

    /// <summary>The projectors one message runs; empty when its projector left the YAML since it was sent.</summary>
    public List<IProjector> Select(HandlerMessage message, EventPayload payload)
    {
        var selected = payload.EventData is ProjectionRefreshRequested request
            ? request.ProjectorNames
            : SelectNames(payload.EventExecutionInfo);

        return selected
            .Where(name => message.IsForEveryHandler || name == message.HandlerName)
            .Distinct(StringComparer.Ordinal)
            .Select(_projectors.GetRequired)
            .ToList();
    }
}
