using EventSourcing.Shared.Interfaces;
using EventSourcing.Shared.Exceptions;
using EventSourcing.Shared.Models;
using IdentityModule.Shared;
using ProjectModule.Domain.Events;
using ProjectModule.Shared;
using SharedModule.Constants;

namespace ProjectModule.Application.Tests;

public sealed partial class ProjectCommandTests
{
    [Theory]
    [InlineData("create", false, true)]
    [InlineData("create", true, false)]
    [InlineData("empty", false, false)]
    [InlineData("reset", true, false)]
    [InlineData("add", false, false)]
    [InlineData("add", true, true)]
    [InlineData("invalid", true, false)]
    [InlineData("auto", false, false)]
    [InlineData("auto", true, true)]
    public async Task ConfigurationGuardsAreEnforced(string operation, bool configured, bool allowed)
    {
        var store = new CapturingEventStoreWithOutbox();
        var handler = CreateHandler(store);
        var id = await CreateSandboxProject(handler, "Configuration guards", "/one");
        var create = new SandboxConfigurationCreatedV1(new UserId(Guid.NewGuid()));
        Task Save(IEvent change) => handler.ExecuteEvents(
            EventPayload.Create(Administrator.Id, id, StateMachineIds.Project, change));
        if (configured)
            await Save(create);

        IEvent change = operation switch
        {
            "create" => create,
            "empty" => new SandboxConfigurationCreatedV1(default),
            "reset" => new LegacySandboxesResetV1(),
            "add" => new SandboxAddedV2(new SandboxId(Guid.NewGuid()), AgentCli.Codex, "/one"),
            "invalid" => new SandboxAddedV2(new SandboxId(Guid.NewGuid()), (AgentCli)100, "/one"),
            "auto" => new SandboxAutoCreateSetV2(true),
            _ => throw new ArgumentOutOfRangeException(nameof(operation))
        };
        var before = store.WriteCount;
        if (allowed)
            await Save(change);
        else
            await Assert.ThrowsAsync<EventValidationException>(() => Save(change));
        Assert.Equal(before + (allowed ? 1 : 0), store.WriteCount);
    }

    [Fact]
    public async Task ConfigurationResetAndNewSandboxesReplayIndependently()
    {
        var store = new CapturingEventStoreWithOutbox();
        var handler = CreateHandler(store);
        var id = await CreateSandboxProject(handler, "Shared coordinator", "/one", "/two");
        var coordinator = new UserId(Guid.NewGuid());
        var first = new SandboxId(Guid.NewGuid());
        var second = new SandboxId(Guid.NewGuid());
        Task Save(IEvent change) => handler.ExecuteEvents(
            EventPayload.Create(Administrator.Id, id, StateMachineIds.Project, change));

        await Save(new SandboxAddedV1(first, coordinator, AgentCli.Codex, "/one"));
        await Save(new SandboxAutoCreateSetV1(true));
        await Save(new LegacySandboxesResetV1());
        var reset = ProjectState(store, id);
        Assert.Empty(reset.Sandboxes);
        Assert.Null(reset.SandboxConfiguration);
        Assert.False(reset.AutoCreateSandboxes);
        Assert.Equal(["/one", "/two"], reset.RepositoryPaths);
        await Save(new SandboxConfigurationCreatedV1(coordinator));
        await Save(new SandboxAutoCreateSetV2(true));
        await Save(new SandboxAddedV2(first, AgentCli.Codex, "/one"));
        await Save(new SandboxAddedV2(second, AgentCli.Codex, "/two"));
        await Save(new SandboxUpdatedV2(first, AgentCli.Codex, "/two"));
        var configured = ProjectState(store, id).SandboxConfiguration!;
        Assert.Equal(coordinator, configured.CoordinatorAgentId);
        Assert.True(configured.AutoCreateSandboxes);
        Assert.Equal(2, configured.Sandboxes.Count);
        Assert.Equal("/two", configured.Sandboxes[first].RepositoryPath);
        await Save(new SandboxRemovedV1(first));
        Assert.Equal(second, Assert.Single(ProjectState(store, id).Sandboxes).Key);
    }
}
