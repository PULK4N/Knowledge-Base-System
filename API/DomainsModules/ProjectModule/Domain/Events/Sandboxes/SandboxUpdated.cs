using EventSourcing.Shared.Interfaces;
using EventSourcing.Shared.Models;
using IdentityModule.Shared;
using ProjectModule.Domain.Models;
using ProjectModule.Shared;

namespace ProjectModule.Domain.Events;

public interface ISandboxUpdated : IEvent;

public readonly record struct SandboxUpdatedV1(
    SandboxId SandboxId,
    UserId AgentId,
    AgentCli AgentCli,
    string RepositoryPath
) : ISandboxUpdated
{
    public object Apply(object stateData, EventExecutionInfo eventExecutionInfo)
    {
        var project = (ProjectStateData)stateData;
        project.SetSandboxCoordinator(AgentId);
        project.Sandboxes[SandboxId] = new Sandbox
        {
            Id = SandboxId,
            AgentId = AgentId,
            AgentCli = AgentCli,
            RepositoryPath = RepositoryPath
        };
        return project;
    }
}

public readonly record struct SandboxUpdatedV2(
    SandboxId SandboxId,
    AgentCli AgentCli,
    string RepositoryPath
) : ISandboxUpdated
{
    public object Apply(object stateData, EventExecutionInfo eventExecutionInfo)
    {
        var project = (ProjectStateData)stateData;
        project.SandboxConfiguration!.Sandboxes[SandboxId] = new Sandbox
        {
            Id = SandboxId,
            AgentCli = AgentCli,
            RepositoryPath = RepositoryPath
        };
        return project;
    }
}
