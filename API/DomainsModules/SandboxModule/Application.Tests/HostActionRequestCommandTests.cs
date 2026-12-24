using ActionModule.Shared.Models;
using IdentityModule.Shared;
using ProjectModule.Application.Commands;
using SandboxModule.Application.Commands;
using SandboxModule.Application.Queries;
using SandboxModule.Shared;

namespace SandboxModule.Application.Tests;

public sealed class HostActionRequestCommandTests
{
    [Fact]
    public async Task AnAcceptedRequestQueuesTheBuiltScriptForItsRepositoryAndRendersTheToolResponse()
    {
        var world = await SandboxTestWorld.Create(interrupt: false, toolResponse: "{actionName} {actionId} -> {outputDir}");

        var result = await world.Request("""{"target":"API"}""").Execute(world.Agent);

        Assert.True(result.Accepted);
        var requestId = result.RequestId!.Value;
        Assert.Equal($"build {requestId} -> /workspace/.sandbox/build_{requestId}/", result.Message);
        var run = Assert.Single(world.QueuedRuns());
        Assert.Equal((requestId, "bash", "dotnet build 'API'", 300d), (run.Id, run.Shell, run.Script, run.TimeoutSeconds));
        Assert.Equal((SandboxTestWorld.RepositoryPath, world.Agent.Id.Value), (run.RepositoryPath, run.AgentId));
        Assert.Equal($".sandbox/build_{requestId}", run.OutputFolder);
    }

    [Theory]
    [InlineData(true, "arrives as a new message")]
    [InlineData(false, "No message follows")]
    public async Task WithoutAToolResponseTheDefaultTextSaysHowToGetTheResult(bool interrupt, string expected)
    {
        var world = await SandboxTestWorld.Create(interrupt: interrupt);

        var result = await world.Request("""{"target":"API"}""").Execute(world.Agent);

        Assert.StartsWith($"Host action build started as {result.RequestId}", result.Message);
        Assert.Contains(expected, result.Message);
    }

    [Theory]
    [InlineData("""{"target":"nope"}""", "That target is not allowed")]
    [InlineData("""{}""", "do not match the action's schema")]
    public async Task ARejectedRequestReturnsTheReasonAndQueuesNothing(string args, string reason)
    {
        var world = await SandboxTestWorld.Create(interrupt: false);

        var result = await world.Request(args).Execute(world.Agent);

        Assert.False(result.Accepted);
        Assert.Null(result.RequestId);
        Assert.Contains(reason, result.Message);
        Assert.Empty(world.QueuedRuns());
    }

    public enum Caller { Agent, AgentWithPreventInterrupt, Administrator }

    [Theory]
    [InlineData(true, Caller.Agent, """{"target":"API"}""", true)]
    [InlineData(true, Caller.AgentWithPreventInterrupt, """{"target":"API"}""", false)]
    [InlineData(true, Caller.Administrator, """{"target":"API"}""", false)]
    [InlineData(true, Caller.Agent, """{"target":"nope"}""", false)]
    [InlineData(false, Caller.Agent, """{"target":"API"}""", false)]
    public async Task InterruptIsSetOnlyForAnAcceptedInterruptActionFromAnInterruptibleAgent(
        bool actionInterrupts,
        Caller caller,
        string args,
        bool expected
    )
    {
        var world = await SandboxTestWorld.Create(interrupt: actionInterrupts);
        var executor = caller switch
        {
            Caller.Agent => world.Agent,
            Caller.AgentWithPreventInterrupt => new Executor
            {
                Id = world.Agent.Id, Permissions = [Permissions.MessagePreventInterrupt]
            },
            _ => SandboxTestWorld.Administrator
        };

        var result = await world.Request(args).Execute(executor);

        Assert.Equal(expected, result.Interrupt);
    }

    [Fact]
    public async Task AnAgentWithoutTheActionsPermissionIsRefused()
    {
        var world = await SandboxTestWorld.Create(interrupt: false);

        await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => world.Request("""{"target":"API"}""").Execute(world.OtherAgent));
    }

    [Fact]
    public async Task AnUnknownActionOrRepositoryIsRefused()
    {
        var world = await SandboxTestWorld.Create(interrupt: false);
        var unknownPath = world.Request("""{"target":"API"}""");
        unknownPath.RepositoryPath = "/repo/unknown";

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => world.Request("{}", action: "deploy").Execute(world.Agent));
        await Assert.ThrowsAsync<InvalidOperationException>(() => unknownPath.Execute(world.Agent));
    }

    [Fact]
    public async Task TheRunnerTakesEachRunOnceAndOnlyFromTheRepositoriesItNames()
    {
        var world = await SandboxTestWorld.Create(interrupt: false);
        var first = (await world.Request("""{"target":"API"}""").Execute(world.Agent)).RequestId!.Value;
        var second = (await world.Request("""{"target":"SPA"}""").Execute(world.Agent)).RequestId!.Value;

        var other = await Pull(world, "/repo/other");
        var taken = await Pull(world, SandboxTestWorld.RepositoryPath, "/repo/other");
        var next = await Pull(world, SandboxTestWorld.RepositoryPath);

        Assert.Empty(other);
        Assert.Equal(first, Assert.Single(taken).Id);
        Assert.Equal(second, Assert.Single(next).Id);
        Assert.Empty(await Pull(world, SandboxTestWorld.RepositoryPath));
    }

    [Fact]
    public async Task OnlyTheAdministratorRunsRunnerActions()
    {
        var world = await SandboxTestWorld.Create(interrupt: false);
        await world.Request("""{"target":"API"}""").Execute(world.Agent);

        Assert.False(await world.Complete(world.QueuedRuns().Single()).IsAuthorized(world.Agent));
        Assert.False(await new PullHostActionRequestsQuery(world.Queues).IsAuthorized(world.Agent));
        Assert.False(await new GetRunnerSandboxesQuery(null!, null!).IsAuthorized(world.Agent));
        Assert.False(await new SendSandboxMessageCommand(world.Handler, null!, world.Projects).IsAuthorized(world.Agent));
    }

    private static Task<List<DTOs.HostActionRequestDto>> Pull(SandboxTestWorld world, params string[] paths) =>
        new PullHostActionRequestsQuery(world.Queues) { RepositoryPaths = [.. paths] }.Execute(SandboxTestWorld.Administrator);
}
