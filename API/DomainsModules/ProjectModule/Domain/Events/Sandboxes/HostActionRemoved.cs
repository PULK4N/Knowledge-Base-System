using EventSourcing.Shared.Interfaces;
using EventSourcing.Shared.Models;
using ProjectModule.Shared;

namespace ProjectModule.Domain.Events;

public interface IHostActionRemoved : IEvent;

/// <summary>Requests already queued keep their built script, so removing the action does not affect them.</summary>
public readonly record struct HostActionRemovedV1(HostActionId ActionId) : IHostActionRemoved
{
    public object Apply(object stateData, EventExecutionInfo eventExecutionInfo)
    {
        var project = (ProjectStateData)stateData;
        project.HostActions.Remove(ActionId);
        return project;
    }
}
