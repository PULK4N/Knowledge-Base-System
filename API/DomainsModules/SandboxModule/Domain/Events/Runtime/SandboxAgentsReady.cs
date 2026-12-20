using System.Collections.Immutable;
using EventSourcing.Shared.Interfaces;
using EventSourcing.Shared.Models;
using IdentityModule.Shared;

namespace SandboxModule.Domain.Events;

public interface ISandboxAgentsReady : IEvent;

public sealed record SandboxAgentsReadyV1(ImmutableArray<UserId> AgentIds) : ISandboxAgentsReady
{
    public object Apply(object stateData, EventExecutionInfo eventExecutionInfo)
    {
        var runtime = (SandboxRuntimeStateData)stateData;
        runtime.ReadyAgents = AgentIds.ToHashSet();
        return runtime;
    }
}
