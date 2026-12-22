using ActionModule.Shared.Models;
using EventSourcing.Shared.Exceptions;
using EventSourcing.Shared.Models;
using IdentityModule.Application.Commands;
using IdentityModule.Application.Queries;
using IdentityModule.Domain.Events;

namespace IdentityModule.Application.Tests;

public sealed class AgentHierarchyTests
{
    private static readonly Executor Admin = IdentityTestContext.Executor;
    private readonly AggregateId _a = AggregateId.FromDatabaseGuid(Guid.NewGuid());
    private readonly AggregateId _b = AggregateId.FromDatabaseGuid(Guid.NewGuid());
    private readonly IdentityTestContext _world = new();

    public AgentHierarchyTests()
    {
        _world.With(_a, new AgentCreatedV1("a", "A", false, []))
            .With(_b, new AgentCreatedV1("b", "B", false, []));
    }

    private SetAgentDelegationsCommand Save(Guid child) => new(_world.Handler)
    {
        AgentId = _a.Value,
        Children = [child],
        ExpectedRevision = 0
    };

    [Fact]
    public async Task ReadsGrantsAfterRenameAndCleansThemOnDelete()
    {
        var query = new GetAgentHierarchyQuery(_world.Handler);
        Assert.Empty((await query.Execute(Admin)).AllowedDelegations);
        var saved = await Save(_b.Value).Execute(Admin);
        Assert.Equal(1u, saved.Revision);
        await new UpdateAgentCommand(_world.Handler) { AgentId = _b.Value, UserName = "renamed" }.Execute(Admin);
        Assert.Equal(_b.Value, Assert.Single((await query.Execute(Admin)).AllowedDelegations[_a.Value]));
        await new DeleteAgentCommand(_world.Handler, new NoProjects()) { AgentId = _b.Value }.Execute(Admin);
        var after = await query.Execute(Admin);
        Assert.Empty(after.AllowedDelegations);
        Assert.Equal(2u, after.Revision);
        await Assert.ThrowsAsync<InvalidOperationException>(() => Save(_b.Value).Execute(Admin));
    }

    [Fact]
    public async Task TwoEditorsCannotCreateOpposingEdges()
    {
        await Save(_b.Value).Execute(Admin);
        var second = new SetAgentDelegationsCommand(_world.Handler)
        {
            AgentId = _b.Value, Children = [_a.Value], ExpectedRevision = 0
        };
        await Assert.ThrowsAsync<EventValidationException>(() => second.Execute(Admin));
        second.ExpectedRevision = 1;
        await Assert.ThrowsAsync<EventValidationException>(() => second.Execute(Admin));
        Assert.Single(_world.Written);
    }

    [Fact]
    public async Task RequiresAdministratorAndActiveAgents()
    {
        var caller = new Executor { Id = Admin.Id, IsAdministrator = false };
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => Save(_b.Value).Execute(caller));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => new GetAgentHierarchyQuery(_world.Handler).Execute(caller));
        await Assert.ThrowsAsync<InvalidOperationException>(() => Save(Guid.NewGuid()).Execute(Admin));
        Assert.Empty(_world.Written);
    }
}
