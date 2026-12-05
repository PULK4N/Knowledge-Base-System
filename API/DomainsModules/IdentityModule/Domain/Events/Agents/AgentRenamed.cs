using EventSourcing.Shared.Interfaces;
using EventSourcing.Shared.Models;

namespace IdentityModule.Domain.Events;

public interface IAgentRenamed : IEvent;

public sealed record AgentRenamedV1(string UserName, string DisplayName) : IAgentRenamed
{
    public object Apply(object stateData, EventExecutionInfo eventExecutionInfo)
    {
        var account = (AccountStateData)stateData;
        account.UserName = UserName;
        account.DisplayName = DisplayName;
        return account;
    }
}
