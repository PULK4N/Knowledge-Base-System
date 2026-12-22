using EventSourcing.Shared.Interfaces;
using EventSourcing.Shared.Models;
using IdentityModule.Shared;
using ProjectModule.Domain.Models;

namespace ProjectModule.Domain.Events;

public interface ISandboxCoordinatorSet : IEvent;

/// <summary>Sets the project's sandbox coordinator, or replaces it.</summary>
public sealed record SandboxCoordinatorSetV1(UserId CoordinatorAgentId) : ISandboxCoordinatorSet
{
    public object Apply(object stateData, EventExecutionInfo eventExecutionInfo)
    {
        var project = (ProjectStateData)stateData;
        project.SetSandboxCoordinator(CoordinatorAgentId);
        return project;
    }
}
