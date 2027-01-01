using EventSourcing.Core.Interfaces;
using EventSourcing.Shared.Containers;
using EventSourcing.Shared.Interfaces;
using HookModule.Application.DTOs;

namespace HookModule.Application;

/// <summary>
/// The events a hook can run on, read from the state machine YAML. A family is the marker interface
/// its versions implement, so AgentTaskCompleted also covers versions added later.
/// </summary>
public sealed class EventCatalog
{
    private readonly Lazy<List<HookEventDto>> _events;
    private readonly Lazy<Dictionary<string, string>> _familyByEvent;

    public EventCatalog(IStateMachineDefinitionProvider definitions)
    {
        // Read on first use: the event types are registered while the application starts.
        _events = new(() => Read(definitions));
        _familyByEvent = new(() => _events.Value
            .SelectMany(family => family.Versions, (family, version) => (version, family.Family))
            .DistinctBy(pair => pair.version)
            .ToDictionary(pair => pair.version, pair => pair.Family, StringComparer.Ordinal));
    }

    public List<HookEventDto> Events => _events.Value;

    public bool Exists(string name) =>
        _familyByEvent.Value.ContainsKey(name) || _familyByEvent.Value.ContainsValue(name);

    /// <summary>Whether a hook linked to the given version or family runs on this event.</summary>
    public bool Matches(string hookEventName, string eventName) =>
        hookEventName == eventName
        || _familyByEvent.Value.TryGetValue(eventName, out var family) && family == hookEventName;

    private static List<HookEventDto> Read(IStateMachineDefinitionProvider definitions) =>
        definitions.GetAll()
            .SelectMany(
                definition => definition.InitializationEvents.Concat(definition.Events.Keys).Distinct(StringComparer.Ordinal),
                (definition, eventName) => (definition.Id, eventName))
            .GroupBy(pair => (pair.Id, Family: FamilyOf(EventTypeContainer.GetEventType(pair.eventName))))
            .Select(group => new HookEventDto(
                group.Key.Family, group.Key.Id, group.Select(pair => pair.eventName).Order(StringComparer.Ordinal).ToList()))
            .OrderBy(hookEvent => hookEvent.Family, StringComparer.Ordinal)
            .ToList();

    private static string FamilyOf(Type eventType) =>
        eventType.GetInterfaces()
            .Where(type => type != typeof(IEvent) && typeof(IEvent).IsAssignableFrom(type))
            .Select(type => type.Name[1..])
            // An event may also implement interfaces shared by many families; its own is named like it.
            .OrderByDescending(family => eventType.Name.StartsWith(family, StringComparison.Ordinal))
            .ThenByDescending(family => family.Length)
            .FirstOrDefault() ?? eventType.Name;
}
