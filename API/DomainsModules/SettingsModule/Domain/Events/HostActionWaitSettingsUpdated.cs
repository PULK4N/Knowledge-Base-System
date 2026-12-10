using EventSourcing.Shared.Interfaces;
using EventSourcing.Shared.Models;

namespace SettingsModule.Domain.Events;

public interface IHostActionWaitSettingsUpdated : IEvent;

public sealed record HostActionWaitSettingsUpdatedV1(int DefaultWaitMinutes) : IHostActionWaitSettingsUpdated
{
    public object Apply(object stateData, EventExecutionInfo eventExecutionInfo)
    {
        var state = (SettingsStateData)stateData;
        state.HostActionDefaultWaitMinutes = DefaultWaitMinutes;
        state.OrderNumber = eventExecutionInfo.OrderNumber;
        return state;
    }
}
