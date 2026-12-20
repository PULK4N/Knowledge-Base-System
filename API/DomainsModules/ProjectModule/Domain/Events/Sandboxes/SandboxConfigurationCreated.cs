using EventSourcing.Shared.Interfaces;
using EventSourcing.Shared.Models;
using IdentityModule.Shared;
using ProjectModule.Domain.Models;

namespace ProjectModule.Domain.Events;

public interface ISandboxConfigurationCreated : IEvent;

public sealed record SandboxConfigurationCreatedV1(UserId CoordinatorAgentId) : ISandboxConfigurationCreated
{
    public object Apply(object stateData, EventExecutionInfo eventExecutionInfo)
    {
        var project = (ProjectStateData)stateData;
        project.SandboxConfiguration = new SandboxConfiguration(CoordinatorAgentId);
        return project;
    }
}
