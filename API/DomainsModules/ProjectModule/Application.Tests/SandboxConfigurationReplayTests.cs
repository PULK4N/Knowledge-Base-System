using EventSourcing.Shared.Interfaces;
using EventSourcing.Shared.Models;
using IdentityModule.Shared;
using ProjectModule.Domain.Events;
using ProjectModule.Shared;
using SharedModule.Constants;

namespace ProjectModule.Application.Tests;

public sealed partial class ProjectCommandTests
{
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
