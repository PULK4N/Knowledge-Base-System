using EventSourcing.Shared.Interfaces;
using EventSourcing.Shared.Models;
using IdentityModule.Shared;

namespace SandboxModule.Domain.Events;

public interface ISandboxThreadAssigned : IEvent;

public sealed record SandboxThreadAssignedV1(Guid ThreadId, UserId AgentId) : ISandboxThreadAssigned
{
    public object Apply(object stateData, EventExecutionInfo eventExecutionInfo)
    {
        var runtime = (SandboxRuntimeStateData)stateData;
        runtime.ThreadOwners[ThreadId] = AgentId;
        return runtime;
    }
}
