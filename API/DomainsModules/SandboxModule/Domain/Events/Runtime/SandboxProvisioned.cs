using EventSourcing.Shared.Interfaces;
using EventSourcing.Shared.Models;

namespace SandboxModule.Domain.Events;

public interface ISandboxProvisioned : IEvent;

public sealed record SandboxProvisionedV1() : ISandboxProvisioned
{
    public object Apply(object stateData, EventExecutionInfo eventExecutionInfo)
    {
        var runtime = (SandboxRuntimeStateData)stateData;
        runtime.ReadyAgents.Clear();
        return runtime;
    }
}
