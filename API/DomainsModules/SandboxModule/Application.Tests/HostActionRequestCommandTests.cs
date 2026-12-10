using ActionModule.Shared.Models;
using EventSourcing.Shared.Exceptions;
using IdentityModule.Shared;
using SandboxModule.Application.Commands;
using SandboxModule.Domain.Events;
using SandboxModule.Shared;

namespace SandboxModule.Application.Tests;

public sealed class HostActionRequestCommandTests
{
    [Fact]
    public async Task AnAcceptedRequestStoresTheBuiltScriptAndRendersTheToolResponse()
    {
        var world = await SandboxTestWorld.Create(interrupt: false, toolResponse: "{actionName} {actionId} -> {outputDir}");

        var result = await world.Request("""{"target":"API"}""").Execute(world.Agent);

        Assert.True(result.Accepted);
        var requestId = result.RequestId!.Value;
        Assert.Equal($"build {requestId} -> /workspace/.sandbox/build_{requestId}/", result.Message);
        var state = world.RequestState(requestId);
        Assert.Equal(("bash", "dotnet build 'API'"), (state.Shell, state.Script));
        Assert.Equal((SandboxTestWorld.RepositoryPath, world.Agent.Id.Value), (state.RepositoryPath, state.AgentId.Value));
        Assert.Equal(TimeSpan.FromMinutes(5), state.Timeout);
        Assert.Equal(HostActionRequestStatus.Requested, state.Status);
    }

    [Fact]
    public async Task WithoutAToolResponseTheDefaultTextIsReturned()
    {
        var world = await SandboxTestWorld.Create(interrupt: false);

        var result = await world.Request("""{"target":"API"}""").Execute(world.Agent);

        Assert.StartsWith($"Host action build started as {result.RequestId}", result.Message);
    }

    [Theory]
    [InlineData("""{"target":"nope"}""", "That target is not allowed")]
    [InlineData("""{}""", "do not match the action's schema")]
    public async Task ARejectedRequestReturnsTheReasonAndWritesNothing(string args, string reason)
    {
        var world = await SandboxTestWorld.Create(interrupt: false);

        var result = await world.Request(args).Execute(world.Agent);

        Assert.False(result.Accepted);
        Assert.Null(result.RequestId);
        Assert.Contains(reason, result.Message);
        Assert.Empty(world.Store.EventsOf<HostActionRequestedV1>());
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
    public async Task TheRunnerClaimsOnceAndThenCompletes()
    {
        var world = await SandboxTestWorld.Create(interrupt: false);
        var requestId = (await world.Request("""{"target":"API"}""").Execute(world.Agent)).RequestId!.Value;

        var claimed = await new ClaimHostActionRequestCommand(world.Handler) { RequestId = requestId }
            .Execute(SandboxTestWorld.Administrator);
        await Assert.ThrowsAsync<EventValidationException>(() =>
            new ClaimHostActionRequestCommand(world.Handler) { RequestId = requestId }
                .Execute(SandboxTestWorld.Administrator));
        await new CompleteHostActionRequestCommand(world.Handler)
        {
            RequestId = requestId, Outcome = HostActionOutcome.Failed, ExitCode = 1, DurationSeconds = 3,
            Files = ["output.log", " "]
        }.Execute(SandboxTestWorld.Administrator);

        Assert.Equal(("dotnet build 'API'", "bash", 300d), (claimed.Script, claimed.Shell, claimed.TimeoutSeconds));
        Assert.Equal($".sandbox/build_{requestId}", claimed.OutputFolder);
        Assert.Equal(SandboxTestWorld.Administrator.Id.Value, claimed.RunnerId);
        var state = world.RequestState(requestId);
        Assert.Equal((HostActionRequestStatus.Completed, HostActionOutcome.Failed, 1),
            (state.Status, state.Outcome!.Value, state.ExitCode!.Value));
        Assert.Equal($"/workspace/.sandbox/build_{requestId}/", state.OutputDir);
        Assert.Equal(["output.log"], state.Files);
    }

    [Fact]
    public async Task AnUnclaimedRequestCannotBeCompleted()
    {
        var world = await SandboxTestWorld.Create(interrupt: false);
        var requestId = (await world.Request("""{"target":"API"}""").Execute(world.Agent)).RequestId!.Value;

        await Assert.ThrowsAsync<EventValidationException>(() => new CompleteHostActionRequestCommand(world.Handler)
        {
            RequestId = requestId, Outcome = HostActionOutcome.Succeeded
        }.Execute(SandboxTestWorld.Administrator));
    }

    [Fact]
    public async Task OnlyTheAdministratorRunsRunnerActions()
    {
        var world = await SandboxTestWorld.Create(interrupt: false);

        Assert.False(await new ClaimHostActionRequestCommand(world.Handler) { RequestId = Guid.NewGuid() }
            .IsAuthorized(world.Agent));
        Assert.False(await new CompleteHostActionRequestCommand(world.Handler) { RequestId = Guid.NewGuid() }
            .IsAuthorized(world.Agent));
        Assert.False(await new Queries.GetOpenHostActionRequestsQuery(null!).IsAuthorized(world.Agent));
        Assert.False(await new Queries.GetRunnerSandboxesQuery(null!, null!).IsAuthorized(world.Agent));
        Assert.False(await new SendSandboxMessageCommand(world.Handler, world.Projects).IsAuthorized(world.Agent));
    }
}
