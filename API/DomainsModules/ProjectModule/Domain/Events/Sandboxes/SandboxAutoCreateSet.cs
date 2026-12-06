using EventSourcing.Shared.Interfaces;
using EventSourcing.Shared.Models;

namespace ProjectModule.Domain.Events;

public interface ISandboxAutoCreateSet : IEvent;

/// <summary>When enabled, host runners create, update and remove the project's sandbox containers.</summary>
public readonly record struct SandboxAutoCreateSetV1(bool Enabled) : ISandboxAutoCreateSet
{
    public object Apply(object stateData, EventExecutionInfo eventExecutionInfo)
    {
        var project = (ProjectStateData)stateData;
        project.AutoCreateSandboxes = Enabled;
        return project;
    }
}
