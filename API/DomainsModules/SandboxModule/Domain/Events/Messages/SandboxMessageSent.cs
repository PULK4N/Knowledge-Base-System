using EventSourcing.Shared.Interfaces;
using EventSourcing.Shared.Models;
using IdentityModule.Shared;
using ProjectModule.Shared;

namespace SandboxModule.Domain.Events;

public interface ISandboxMessageSent : IEvent;

public readonly record struct SandboxMessageSentV1(
    ProjectId ProjectId,
    SandboxId SandboxId,
    UserId AgentId,
    Guid? ThreadId,
    string Text
) : ISandboxMessageSent
{
    public object Apply(object stateData, EventExecutionInfo eventExecutionInfo)
    {
        var message = (SandboxMessageStateData)stateData;
        message.IsCreated = true;
        message.ProjectId = ProjectId;
        message.SandboxId = SandboxId;
        message.AgentId = AgentId;
        message.ThreadId = ThreadId;
        message.Text = Text;
        message.SentAt = eventExecutionInfo.Timestamp;
        return message;
    }
}
