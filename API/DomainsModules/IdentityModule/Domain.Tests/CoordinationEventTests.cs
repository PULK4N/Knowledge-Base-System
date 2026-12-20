using EventSourcing.Shared.Interfaces;
using EventSourcing.Shared.Models;
using IdentityModule.Domain.Events;
using IdentityModule.Shared;

namespace IdentityModule.Domain.Tests;

public sealed class CoordinationEventTests
{
    private static readonly UserId Coordinator = new(Guid.NewGuid());
    private static readonly UserId Developer = new(Guid.NewGuid());
    private static readonly UserId Reviewer = new(Guid.NewGuid());
    private static readonly UserId Tester = new(Guid.NewGuid());

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ReplaysSharedDescendantsAndRemovesEmptyEntries(bool delete)
    {
        var id = AggregateId.FromDatabaseGuid(Guid.NewGuid());
        var history = new List<EventPayload>();
        AgentCoordinationStateData Apply(IEvent change)
        {
            var payload = EventPayload.Create(IdentityStateMachine.Executor, id,
                "agent-coordination-state-machine", change);
            payload.EventExecutionInfo.OrderNumber = (uint)history.Count + 1;
            history.Add(payload);
            return (AgentCoordinationStateData)IdentityStateMachine.Calculator().Calculate(history, []).StateData;
        }

        Assert.Single(Apply(new AgentDelegationsSetV1(Coordinator, [Developer, Reviewer], 0)).AllowedDelegations);
        Apply(new AgentDelegationsSetV1(Developer, [Tester], 1));
        var graph = Apply(new AgentDelegationsSetV1(Reviewer, [Tester], 2));
        Assert.True(graph.ReachableFrom(Coordinator).SetEquals([Coordinator, Developer, Reviewer, Tester]));
        Assert.False(graph.AllowedDelegations.ContainsKey(Tester));

        graph = Apply(delete ? new AgentRemovedFromCoordinationV1(Developer) : new AgentDelegationsSetV1(Developer, [], 3));
        Assert.False(graph.AllowedDelegations.ContainsKey(Developer));
        Assert.Equal(!delete, graph.AllowedDelegations[Coordinator].Contains(Developer));
        Assert.Contains(Tester, graph.AllowedDelegations[Reviewer]);
        graph = Apply(new AgentRemovedFromCoordinationV1(Tester));
        Assert.Single(graph.AllowedDelegations);
        Assert.Equal(5u, graph.Revision);
    }
}
