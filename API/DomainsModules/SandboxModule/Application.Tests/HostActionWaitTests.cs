using SandboxModule.Application.DTOs;
using SandboxModule.Application.Queries;
using SandboxModule.Shared;
using SettingsModule.Shared;

namespace SandboxModule.Application.Tests;

public sealed class HostActionWaitTests
{
    private const string Args = """{"target":"API"}""";
    private static readonly TimeSpan Long = TimeSpan.FromMinutes(1);

    [Fact]
    public async Task OnlyAnAcceptedRequestGetsAWaiter()
    {
        var world = await SandboxTestWorld.Create(interrupt: false);

        var accepted = await world.Request(Args).Execute(world.Agent);
        var rejected = await world.Request("""{"target":"nope"}""").Execute(world.Agent);

        Assert.True(world.Waiters.TryGet(accepted.RequestId!.Value, out _));
        Assert.False(rejected.Accepted);
    }

    [Fact]
    public async Task AWaitWakesWhenTheRequestCompletes()
    {
        var world = await SandboxTestWorld.Create(interrupt: false, resultMessage: "{actionName} {status}");
        var run = await Request(world, world.Agent);

        var waiting = Wait(world, run.Id, Long, world.Waiters);
        Assert.False(waiting.IsCompleted);
        await Complete(world, run);

        Assert.Equal(new HostActionWaitResult(true, "build succeeded"), await waiting.WaitAsync(TimeSpan.FromSeconds(10)));
    }

    [Fact]
    public async Task AWaitOnACompletedRequestReturnsTheResultAtOnce()
    {
        var world = await SandboxTestWorld.Create(interrupt: false, resultMessage: "{actionName} {status}");
        var run = await Request(world, world.Agent);
        await Complete(world, run);

        Assert.Equal(new HostActionWaitResult(true, "build succeeded"), await Wait(world, run.Id, Long, world.Waiters));
    }

    [Fact]
    public async Task AWaitThatRunsOutSaysItIsNotCompleted()
    {
        var world = await SandboxTestWorld.Create(interrupt: false);
        var run = await Request(world, world.Agent);

        Assert.Equal(new HostActionWaitResult(false, null),
            await Wait(world, run.Id, TimeSpan.FromMilliseconds(50), world.Waiters));
    }

    [Fact]
    public async Task AWaitOnAnUnknownRequestOrOneMadeBeforeARestartReturnsNothing()
    {
        var world = await SandboxTestWorld.Create(interrupt: false);
        var run = await Request(world, world.Agent);

        Assert.Null(await Wait(world, Guid.NewGuid(), Long, world.Waiters));
        Assert.Null(await Wait(world, run.Id, Long, new HostActionWaiters(TimeProvider.System)));
    }

    [Fact]
    public async Task AnAgentOnTheHostGetsNoQueueMessagesButItsWaitWakes()
    {
        // The administrator may run every action but is no sandbox's agent.
        var world = await SandboxTestWorld.Create(interrupt: false, autoCompact: true);
        var run = await Request(world, SandboxTestWorld.Administrator);
        world.Waiters.TryGet(run.Id, out var waiter);

        await Complete(world, run);

        Assert.Empty(world.Queues.AgentQueues());
        Assert.True(waiter!.IsCompletedSuccessfully);
    }

    private static async Task<HostActionRequestDto> Request(SandboxTestWorld world, ActionModule.Shared.Models.Executor executor)
    {
        var requestId = (await world.Request(Args).Execute(executor)).RequestId!.Value;
        return world.QueuedRuns().Single(run => run.Id == requestId);
    }

    private static async Task Complete(SandboxTestWorld world, HostActionRequestDto run)
    {
        var command = world.Complete(run);
        command.Outcome = HostActionOutcome.Succeeded;
        command.ExitCode = 0;
        await command.Execute(SandboxTestWorld.Administrator);
    }

    private static Task<HostActionWaitResult?> Wait(
        SandboxTestWorld world,
        Guid requestId,
        TimeSpan waitTime,
        HostActionWaiters waiters
    ) =>
        new WaitForHostActionQuery(waiters, new FixedWaitSettings(waitTime))
        {
            RequestId = requestId, Aborted = CancellationToken.None
        }.Execute(world.Agent);

    private sealed class FixedWaitSettings(TimeSpan waitTime) : IHostActionWaitSettings
    {
        public Task<TimeSpan> GetDefaultWaitTime() => Task.FromResult(waitTime);
    }
}
