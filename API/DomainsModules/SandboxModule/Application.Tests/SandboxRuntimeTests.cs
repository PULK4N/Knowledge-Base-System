using EventSourcing.Shared.Interfaces;
using EventSourcing.Shared.Models;
using IdentityModule.Shared;
using SandboxModule.Domain;
using SandboxModule.Domain.Events;
using SharedModule.Constants;

namespace SandboxModule.Application.Tests;

public sealed class SandboxRuntimeTests
{
    internal static Task Save(SandboxTestWorld world, IEvent change) =>
        world.Handler.ExecuteEvents(EventPayload.Create(SandboxTestWorld.Administrator.Id,
            AggregateId.FromDatabaseGuid(world.SandboxId), StateMachineIds.SandboxRuntime, change));

    [Theory]
    [InlineData("empty thread")]
    [InlineData("different owner")]
    [InlineData("unknown")]
    public async Task RestrictsAssignmentsToTheCurrentSupervisorAndOwner(string violation)
    {
        var world = await SandboxTestWorld.Create(false);
        var thread = Guid.NewGuid();
        var owner = new UserId(world.Agent.Id.Value);
        var other = new UserId(world.OtherAgent.Id.Value);
        await Save(world, new SandboxProvisionedV1());
        await Save(world, new SandboxAgentsReadyV1([owner, other]));
        await Save(world, new SandboxThreadAssignedV1(thread, owner));
        var change = violation switch
        {
            "empty thread" => new SandboxThreadAssignedV1(Guid.Empty, owner),
            "different owner" => new SandboxThreadAssignedV1(thread, other),
            _ => new SandboxThreadAssignedV1(Guid.NewGuid(), new UserId(Guid.NewGuid()))
        };
        var before = world.Store.Written.Count;
        await Assert.ThrowsAsync<EventSourcing.Shared.Exceptions.EventValidationException>(() => Save(world, change));
        Assert.Equal(before, world.Store.Written.Count);
    }

    [Fact]
    public async Task ReprovisioningKeepsThreadOwnershipAndClearsReadiness()
    {
        var world = await SandboxTestWorld.Create(false);
        var thread = Guid.NewGuid();
        var owner = new UserId(world.Agent.Id.Value);
        await Save(world, new SandboxProvisionedV1());
        await Save(world, new SandboxAgentsReadyV1([owner]));
        await Save(world, new SandboxThreadAssignedV1(thread, owner));
        await Save(world, new SandboxProvisionedV1());
        var state = await world.Handler.GetByAggregateId(AggregateId.FromDatabaseGuid(world.SandboxId));
        var runtime = Assert.IsType<SandboxRuntimeStateData>(state!.StateData);
        Assert.Empty(runtime.ReadyAgents);
        Assert.Equal(owner, runtime.ThreadOwners[thread]);
    }
}
