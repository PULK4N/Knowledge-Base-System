using EventSourcing.Shared.Models;
using SandboxModule.Application.Commands;
using SandboxModule.Application.DTOs;
using SandboxModule.Application.Queries;
using SandboxModule.Domain.Events;
using SandboxModule.Shared;
using SettingsModule.Shared;

namespace SandboxModule.Application.Tests;

public sealed class HostActionWaitTests
{
    private const string Args = """{"target":"API"}""";
    private static readonly TimeSpan Long = TimeSpan.FromMinutes(1);

    [Fact]
    public async Task ARequestGetsAWaiterOnlyOnceItsEventIsSaved()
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
        var requestId = await Request(world);

        var waiting = Wait(world, requestId, Long, world.Waiters);
        Assert.False(waiting.IsCompleted);
        await Complete(world, requestId, runHook: true);

        Assert.Equal(new HostActionWaitResult(true, HostActionRequestStatus.Completed, "build succeeded"),
            await waiting.WaitAsync(TimeSpan.FromSeconds(10)));
        Assert.False(world.Waiters.TryGet(requestId, out _));
    }

    [Fact]
    public async Task AWaitOnACompletedRequestReturnsTheResultAtOnce()
    {
        var world = await SandboxTestWorld.Create(interrupt: false, resultMessage: "{actionName} {status}");
        var requestId = await Request(world);
        await Complete(world, requestId, runHook: true);

        Assert.Equal(new HostActionWaitResult(true, HostActionRequestStatus.Completed, "build succeeded"),
            await Wait(world, requestId, Long, world.Waiters));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AWaitThatRunsOutReturnsTheCurrentStatus(bool claimed)
    {
        var world = await SandboxTestWorld.Create(interrupt: false);
        var requestId = await Request(world);
        if (claimed)
            await new ClaimHostActionRequestCommand(world.Handler) { RequestId = requestId }
                .Execute(SandboxTestWorld.Administrator);

        var result = await Wait(world, requestId, TimeSpan.FromMilliseconds(50), world.Waiters);

        Assert.Equal(new HostActionWaitResult(false,
            claimed ? HostActionRequestStatus.Claimed : HostActionRequestStatus.Requested, null), result);
        Assert.True(world.Waiters.TryGet(requestId, out _));
    }

    [Fact]
    public async Task AWaitOnAnUnknownRequestReturnsNothing()
    {
        var world = await SandboxTestWorld.Create(interrupt: false);

        Assert.Null(await Wait(world, Guid.NewGuid(), Long, world.Waiters));
    }

    [Fact]
    public async Task AnOpenRequestWithoutAWaiterCannotBeWaitedOn()
    {
        // As after an API restart: the request is open but no waiter exists for it.
        var world = await SandboxTestWorld.Create(interrupt: false);
        var requestId = await Request(world);
        var afterRestart = new HostActionWaiters();

        Assert.Null(await Wait(world, requestId, Long, afterRestart));
        Assert.False(afterRestart.TryGet(requestId, out _));
    }

    [Fact]
    public async Task AnAgentOnTheHostGetsNoQueueMessagesButItsWaitWakes()
    {
        // The administrator may run every action but is no sandbox's agent.
        var world = await SandboxTestWorld.Create(interrupt: false, autoCompact: true);
        var requestId = (await world.Request(Args).Execute(SandboxTestWorld.Administrator)).RequestId!.Value;
        world.Waiters.TryGet(requestId, out var waiter);
        await Complete(world, requestId, runHook: false);

        Assert.Empty(await SandboxMessageAndQueueTests.RunHook(world, Single<HostActionRequestedV1>(world)));
        Assert.Empty(await SandboxMessageAndQueueTests.RunHook(world, Single<HostActionCompletedV1>(world)));
        Assert.True(waiter!.IsCompletedSuccessfully);
    }

    private static async Task<Guid> Request(SandboxTestWorld world) =>
        (await world.Request(Args).Execute(world.Agent)).RequestId!.Value;

    private static async Task Complete(SandboxTestWorld world, Guid requestId, bool runHook)
    {
        await new ClaimHostActionRequestCommand(world.Handler) { RequestId = requestId }
            .Execute(SandboxTestWorld.Administrator);
        await new CompleteHostActionRequestCommand(world.Handler)
        {
            RequestId = requestId, Outcome = HostActionOutcome.Succeeded, ExitCode = 0, Files = []
        }.Execute(SandboxTestWorld.Administrator);
        if (runHook)
            await SandboxMessageAndQueueTests.RunHook(world, Single<HostActionCompletedV1>(world));
    }

    private static EventPayload Single<TEvent>(SandboxTestWorld world) =>
        world.Store.Written.Single(payload => payload.EventData is TEvent);

    private static Task<HostActionWaitResult?> Wait(
        SandboxTestWorld world,
        Guid requestId,
        TimeSpan waitTime,
        HostActionWaiters waiters
    ) =>
        new WaitForHostActionQuery(waiters, world.Handler, new FixedWaitSettings(waitTime))
        {
            RequestId = requestId, Aborted = CancellationToken.None
        }.Execute(world.Agent);

    private sealed class FixedWaitSettings(TimeSpan waitTime) : IHostActionWaitSettings
    {
        public Task<TimeSpan> GetDefaultWaitTime() => Task.FromResult(waitTime);
    }
}
