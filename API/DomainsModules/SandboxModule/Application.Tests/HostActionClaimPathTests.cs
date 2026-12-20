using ActionModule.Shared.Models;
using ProjectModule.Shared;
using SandboxModule.Application.Queries;

namespace SandboxModule.Application.Tests;

/// <summary>A managed sandbox key replaces the path a container sends with its sandbox's host folder.</summary>
public sealed class HostActionClaimPathTests
{
    [Theory]
    [InlineData("/workspace")]
    [InlineData("/repo/other")]
    public async Task A_managed_request_runs_in_the_sandbox_folder_whatever_path_it_sends(string sent)
    {
        var world = await SandboxTestWorld.Create(interrupt: false);
        var request = world.Request("""{"target":"API"}""");
        request.RepositoryPath = sent;

        var result = await request.Execute(Managed(world));

        Assert.True(result.Accepted);
        Assert.Equal(SandboxTestWorld.RepositoryPath, world.RequestState(result.RequestId!.Value).RepositoryPath);
    }

    [Fact]
    public async Task A_managed_agent_lists_its_sandbox_project_actions_from_the_container_path()
    {
        var world = await SandboxTestWorld.Create(interrupt: false);

        var actions = await new ListHostActionsQuery(world.Projects) { RepositoryPath = "/workspace" }
            .Execute(Managed(world));

        Assert.Equal(["build"], actions.Select(action => action.Name));
    }

    [Fact]
    public async Task A_request_without_claims_still_resolves_by_its_path()
    {
        var world = await SandboxTestWorld.Create(interrupt: false);
        var request = world.Request("""{"target":"API"}""");
        request.RepositoryPath = "/workspace";

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => request.Execute(world.Agent));

        Assert.Contains("/workspace", error.Message);
    }

    private static Executor Managed(SandboxTestWorld world) => new()
    {
        Id = world.Agent.Id,
        Permissions = world.Agent.Permissions,
        SandboxSession = new SandboxSession(new ProjectId(world.ProjectId), new SandboxId(world.SandboxId))
    };
}
