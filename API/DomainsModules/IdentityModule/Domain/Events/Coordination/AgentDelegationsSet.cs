using System.Collections.Immutable;
using EventSourcing.Shared.Interfaces;
using EventSourcing.Shared.Models;
using IdentityModule.Shared;

namespace IdentityModule.Domain.Events;

public interface IAgentDelegationsSet : IEvent;

public sealed record AgentDelegationsSetV1(
    UserId AgentId, ImmutableArray<UserId> Children, uint ExpectedRevision
) : IAgentDelegationsSet
{
    public object Apply(object stateData, EventExecutionInfo eventExecutionInfo)
    {
        var graph = (AgentCoordinationStateData)stateData;
        if (Children.IsEmpty)
            graph.AllowedDelegations.Remove(AgentId);
        else
            graph.AllowedDelegations[AgentId] = Children.ToHashSet();
        graph.Revision++;
        return graph;
    }
}
