using EventSourcing.Core;
using EventSourcing.Persistence.Interfaces;
using EventSourcing.Shared.Models;
using SettingsModule.Domain;
using SharedModule.Constants;

namespace SettingsModule.Application;

/// <summary>Reads the global settings by replaying the singleton settings aggregate; settings have no projection.</summary>
public sealed class SettingsState(IEventStore eventStore, StateCalculator calculator)
{
    /// <summary>Null when the settings were never initialized.</summary>
    public async Task<SettingsStateData?> Get()
    {
        var id = AggregateId.FromDatabaseGuid(StateDataAggregateIds.Settings);
        var events = (await eventStore.GetEvents([id])).GetValueOrDefault(id) ?? [];
        if (events.Count == 0)
            return null;
        var state = (SettingsStateData)calculator.Calculate(
            events.OrderBy(value => value.EventExecutionInfo.OrderNumber).ToList(), []).StateData;
        return state.IsInitialized ? state : null;
    }
}
