using EventSourcing.Shared.Interfaces;
using EventSourcing.Shared.Models;

namespace ProjectModule.Domain.Events;

public interface ILegacySandboxesReset : IEvent;

public sealed record LegacySandboxesResetV1() : ILegacySandboxesReset
{
    public object Apply(object stateData, EventExecutionInfo eventExecutionInfo)
    {
        var project = (ProjectStateData)stateData;
        project.ResetLegacySandboxes();
        return project;
    }
}
