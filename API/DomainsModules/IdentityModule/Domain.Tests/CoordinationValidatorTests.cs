using EventSourcing.Core;
using EventSourcing.Shared.Exceptions;
using EventSourcing.Shared.Models;
using IdentityModule.Domain.Events;
using IdentityModule.Shared;

namespace IdentityModule.Domain.Tests;

public sealed class CoordinationValidatorTests
{
    [Theory]
    [InlineData("leaf", true)]
    [InlineData("revoke", true)]
    [InlineData("self", false)]
    [InlineData("direct", false)]
    [InlineData("indirect", false)]
    [InlineData("duplicate", false)]
    [InlineData("empty", false)]
    [InlineData("concurrent", false)]
    public async Task RejectsInvalidReplacementWithoutPartialWrites(string scenario, bool valid)
    {
        var coordinator = new UserId(Guid.NewGuid());
        var developer = new UserId(Guid.NewGuid());
        var reviewer = new UserId(Guid.NewGuid());
        var tester = new UserId(Guid.NewGuid());
        var store = new InMemoryEventStore([]);
        var id = AggregateId.FromDatabaseGuid(Guid.NewGuid());
        var handler = new StateMachineHandler(IdentityStateMachine.Calculator(), store);
        Task Save(AgentDelegationsSetV1 change) => handler.ExecuteEvents(EventPayload.Create(
            IdentityStateMachine.Executor, id, "agent-coordination-state-machine", change));
        await Save(new(coordinator, [developer], 0));
        await Save(new(developer, [reviewer], 1));

        AgentDelegationsSetV1 update = scenario switch
        {
            "leaf" => new(reviewer, [tester], 2),
            "revoke" => new(developer, [], 2),
            "self" => new(reviewer, [reviewer], 2),
            "direct" => new(reviewer, [developer], 2),
            "indirect" => new(reviewer, [coordinator, tester], 2),
            "duplicate" => new(reviewer, [tester, tester], 2),
            "empty" => new(reviewer, [default], 2),
            "concurrent" => new(reviewer, [tester], 1),
            _ => throw new ArgumentOutOfRangeException(nameof(scenario))
        };
        if (valid)
            await Save(update);
        else
            await Assert.ThrowsAsync<EventValidationException>(() => Save(update));

        Assert.Equal(valid ? 3 : 2, store.Written.Count);
    }
}
