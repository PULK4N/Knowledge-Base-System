using EventSourcing.Shared.Interfaces;
using EventSourcing.Shared.Models;
using IdentityModule.Shared;

namespace IdentityModule.Domain.Events;

public interface IAgentRemovedFromCoordination : IEvent;

public sealed record AgentRemovedFromCoordinationV1(UserId AgentId) : IAgentRemovedFromCoordination
{
    public object Apply(object stateData, EventExecutionInfo eventExecutionInfo)
    {
        var graph = (AgentCoordinationStateData)stateData;
        graph.AllowedDelegations.Remove(AgentId);
        foreach (var (parent, children) in graph.AllowedDelegations.ToList())
            if (children.Remove(AgentId) && children.Count == 0)
                graph.AllowedDelegations.Remove(parent);

        graph.Revision++;
        return graph;
    }
}
