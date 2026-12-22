using EventSourcing.Shared.Interfaces;
using EventSourcing.Shared.Models;

namespace IdentityModule.Domain.Events;

public interface IAgentModelSet : IEvent;

/// <summary>The model and reasoning the agent's sandbox process runs on; empty means the sandbox default.</summary>
public sealed record AgentModelSetV1(string Model, string Reasoning) : IAgentModelSet
{
    public object Apply(object stateData, EventExecutionInfo eventExecutionInfo)
    {
        var account = (AccountStateData)stateData;
        account.Model = Model;
        account.Reasoning = Reasoning;
        return account;
    }
}
