using EventSourcing.Shared.Interfaces;
using EventSourcing.Shared.Models;
using IdentityModule.Shared;
using ProjectModule.Shared;
using SandboxModule.Shared;

namespace SandboxModule.Domain.Events;

public interface IHostActionRequested : IEvent;

public readonly record struct HostActionRequestedV1(
    ProjectId ProjectId,
    HostActionId ActionId,
    string ActionName,
    string Args,
    string Shell,
    string Script,
    string RepositoryPath,
    UserId AgentId,
    Guid SessionId,
    ActionWeight Weight,
    TimeSpan Timeout,
    bool AutoCompact,
    string ResultMessage
) : IHostActionRequested
{
    public object Apply(object stateData, EventExecutionInfo eventExecutionInfo)
    {
        var request = (HostActionRequestStateData)stateData;
        request.IsCreated = true;
        request.Status = HostActionRequestStatus.Requested;
        request.ProjectId = ProjectId;
        request.ActionId = ActionId;
        request.ActionName = ActionName;
        request.Args = Args;
        request.Shell = Shell;
        request.Script = Script;
        request.RepositoryPath = RepositoryPath;
        request.AgentId = AgentId;
        request.SessionId = SessionId;
        request.Weight = Weight;
        request.Timeout = Timeout;
        request.AutoCompact = AutoCompact;
        request.ResultMessage = ResultMessage;
        request.RequestedAt = eventExecutionInfo.Timestamp;
        return request;
    }
}

public readonly record struct HostActionRequestedV2(
    HostActionRequestedV1 Request, SandboxId SandboxId
) : IHostActionRequested
{
    public object Apply(object stateData, EventExecutionInfo eventExecutionInfo)
    {
        var request = (HostActionRequestStateData)Request.Apply(stateData, eventExecutionInfo);
        request.SandboxId = SandboxId;
        return request;
    }
}
