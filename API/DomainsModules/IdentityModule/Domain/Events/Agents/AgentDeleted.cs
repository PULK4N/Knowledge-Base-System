using EventSourcing.Shared.Interfaces;
using EventSourcing.Shared.Models;

namespace IdentityModule.Domain.Events;

public interface IAgentDeleted : IEvent;

/// <summary>
/// Marks the agent deleted, which also frees its username. Its project permissions are kept so the
/// delete command can clear the agent's grants on those projects.
/// </summary>
public sealed record AgentDeletedV1 : IAgentDeleted
{
    public object Apply(object stateData, EventExecutionInfo eventExecutionInfo)
    {
        var account = (AccountStateData)stateData;
        account.IsDeleted = true;
        return account;
    }
}
