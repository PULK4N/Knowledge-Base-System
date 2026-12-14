using ActionModule.Shared.Models;
using ProjectModule.Shared;
using SandboxModule.Application.Queries;

namespace SandboxModule.Application.Tests;

public sealed class HostActionQueryTests
{
    public enum Caller { Agent, OtherAgent, Administrator }

    [Theory]
    [InlineData(Caller.Agent, true)]
    [InlineData(Caller.Administrator, true)]
    [InlineData(Caller.OtherAgent, false)]
    public async Task OnlyActionsTheCallerMayRunAreListedAndReturned(Caller caller, bool permitted)
    {
        var world = await SandboxTestWorld.Create(interrupt: false);
        var executor = Executor(world, caller);

        var list = await new ListHostActionsQuery(world.Projects) { RepositoryPath = SandboxTestWorld.RepositoryPath }
            .Execute(executor);
        var action = await new GetHostActionQuery(world.Projects)
        {
            RepositoryPath = SandboxTestWorld.RepositoryPath, Action = "build"
        }.Execute(executor);

        Assert.Equal(permitted ? ["build"] : [], list.Select(summary => summary.Name));
        Assert.Equal(permitted, action is not null);
    }

    [Fact]
    public async Task TheListGivesTheFirstLineAndGetTheWholeAction()
    {
        var world = await SandboxTestWorld.Create(interrupt: true, description: "Builds a project.\nSlow on cold caches.");

        var summary = Assert.Single(await new ListHostActionsQuery(world.Projects)
        {
            RepositoryPath = SandboxTestWorld.RepositoryPath
        }.Execute(world.Agent));
        var action = await new GetHostActionQuery(world.Projects)
        {
            RepositoryPath = SandboxTestWorld.RepositoryPath, Action = "build"
        }.Execute(world.Agent);

        Assert.Equal("Builds a project.", summary.Description);
        Assert.NotNull(action);
        Assert.Equal("Builds a project.\nSlow on cold caches.", action.Description);
        Assert.Equal("string", action.ArgsSchema.GetProperty("properties").GetProperty("target").GetProperty("type").GetString());
        Assert.Equal((ActionWeight.Heavy, TimeSpan.FromMinutes(5), true, true),
            (action.Weight, action.Timeout, action.AutoCompact, action.Interrupt));
    }

    [Fact]
    public async Task AnUnknownRepositoryPathIsAnError()
    {
        var world = await SandboxTestWorld.Create(interrupt: false);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            new ListHostActionsQuery(world.Projects) { RepositoryPath = "/repo/unknown" }.Execute(world.Agent));
    }

    private static Executor Executor(SandboxTestWorld world, Caller caller) => caller switch
    {
        Caller.Agent => world.Agent,
        Caller.OtherAgent => world.OtherAgent,
        _ => SandboxTestWorld.Administrator
    };
}
