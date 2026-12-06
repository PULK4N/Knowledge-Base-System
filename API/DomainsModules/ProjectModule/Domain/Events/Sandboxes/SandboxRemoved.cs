using EventSourcing.Shared.Interfaces;
using EventSourcing.Shared.Models;
using ProjectModule.Shared;

namespace ProjectModule.Domain.Events;

public interface ISandboxRemoved : IEvent;

public readonly record struct SandboxRemovedV1(SandboxId SandboxId) : ISandboxRemoved
{
    public object Apply(object stateData, EventExecutionInfo eventExecutionInfo)
    {
        var project = (ProjectStateData)stateData;
        project.Sandboxes.Remove(SandboxId);
        return project;
    }
}
