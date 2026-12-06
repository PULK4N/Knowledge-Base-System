using EventSourcing.Shared.Interfaces;
using EventSourcing.Shared.Models;
using IdentityModule.Shared;
using SandboxModule.Shared;

namespace SandboxModule.Domain.Events;

public interface IHostActionClaimed : IEvent;

/// <summary>A runner took the request; no other runner may run it.</summary>
public readonly record struct HostActionClaimedV1(UserId RunnerId) : IHostActionClaimed
{
    public object Apply(object stateData, EventExecutionInfo eventExecutionInfo)
    {
        var request = (HostActionRequestStateData)stateData;
        request.Status = HostActionRequestStatus.Claimed;
        request.RunnerId = RunnerId;
        request.ClaimedAt = eventExecutionInfo.Timestamp;
        return request;
    }
}
