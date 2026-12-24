using ActionModule.Shared.Models;
using IdentityModule.Shared;
using MemoryModule.Application.Commands;
using MemoryModule.Domain.Events;
using MemoryModule.Domain.Models;
using ProjectModule.Application.Commands;
using ProjectModule.Application.Exceptions;
using ProjectModule.Shared;

namespace SandboxModule.Application.Tests;

public sealed class SandboxDirectMessageTests
{
    private readonly FakeSandboxServer _server = new();

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AMessageInASessionGoesToTheAgentThatOwnsIt(bool interrupt)
    {
        var world = await SandboxTestWorld.Create(interrupt: false);
        var threadId = await SessionOf(world, world.OtherAgent, world.SandboxId);

        var result = await Send(world, threadId, interrupt).Execute(SandboxTestWorld.Administrator);

        Assert.Equal([$"send {world.SandboxId} {world.OtherAgent.Id.Value} {threadId} Build it {interrupt}"], _server.Calls);
        Assert.Equal((await world.Projects.Session(threadId))!.Id.Value, result.SessionId);
        Assert.Empty(world.Queues.AgentQueues());
    }

    [Fact]
    public async Task ANewSessionIsStoredForTheCoordinatorBeforeItsFirstTextIsSent()
    {
        var world = await SandboxTestWorld.Create(interrupt: false);
        var storedBeforeSend = false;
        _server.OnSend = async () => storedBeforeSend = await world.Projects.Session(_server.NewThreadId) is not null;

        var result = await Send(world, null, false).Execute(SandboxTestWorld.Administrator);

        Assert.True(storedBeforeSend);
        Assert.Null(result.Error);
        var session = (await world.Projects.Session(_server.NewThreadId))!;
        Assert.Equal((result.SessionId, world.Agent.Id.Value, world.SandboxId, world.ProjectId),
            (session.Id.Value, session.AgentId!.Value.Value, session.SandboxId!.Value.Value, session.ProjectId!.Value.Value));
        Assert.Equal(
            [
                $"start {world.SandboxId} {world.Agent.Id.Value}",
                $"send {world.SandboxId} {world.Agent.Id.Value} {_server.NewThreadId} Build it False"
            ],
            _server.Calls);
    }

    [Fact]
    public async Task TheAgentsFirstHookJoinsTheStoredSession()
    {
        var world = await SandboxTestWorld.Create(interrupt: false);
        var result = await Send(world, null, false).Execute(SandboxTestWorld.Administrator);

        await RecordCommentary(world, world.Agent, world.SandboxId, _server.NewThreadId);

        var session = (await world.Projects.Session(_server.NewThreadId))!;
        Assert.Equal(result.SessionId, session.Id.Value);
        Assert.Single(session.ChatPrompts);
        Assert.Single(world.Store.EventsOf<SessionAggregateMapAddedV1>());
    }

    [Fact]
    public async Task ANewSessionWhoseFirstTextFailedIsStillReturned()
    {
        var world = await SandboxTestWorld.Create(interrupt: false);
        _server.Failure = new SandboxRefusedException("Codex failed.");

        var result = await Send(world, null, false).Execute(SandboxTestWorld.Administrator);

        Assert.Equal("Codex failed.", result.Error);
        Assert.Equal(result.SessionId, (await world.Projects.Session(_server.NewThreadId))!.Id.Value);
    }

    [Fact]
    public async Task AFailureInAnExistingSessionReachesTheCaller()
    {
        var world = await SandboxTestWorld.Create(interrupt: false);
        var threadId = await SessionOf(world, world.Agent, world.SandboxId);
        _server.Failure = new SandboxRefusedException("Compacting is in progress.");

        await Assert.ThrowsAsync<SandboxRefusedException>(() =>
            Send(world, threadId, false).Execute(SandboxTestWorld.Administrator));
        await Assert.ThrowsAsync<SandboxRefusedException>(() =>
            Stop(world, threadId).Execute(SandboxTestWorld.Administrator));
    }

    [Fact]
    public async Task StopReachesTheAgentThatOwnsTheSession()
    {
        var world = await SandboxTestWorld.Create(interrupt: false);
        var threadId = await SessionOf(world, world.OtherAgent, world.SandboxId);

        Assert.True(await Stop(world, threadId).Execute(SandboxTestWorld.Administrator));

        Assert.Equal([$"stop {world.SandboxId} {world.OtherAgent.Id.Value} {threadId}"], _server.Calls);
    }

    [Theory]
    [InlineData("unknown sandbox")]
    [InlineData("unknown thread")]
    [InlineData("another sandbox's session")]
    public async Task AWrongTargetReachesNoSandbox(string target)
    {
        var world = await SandboxTestWorld.Create(interrupt: false);
        var threadId = target switch
        {
            "unknown thread" => Guid.NewGuid(),
            "another sandbox's session" => await SessionOf(world, world.Agent, Guid.NewGuid()),
            _ => await SessionOf(world, world.Agent, world.SandboxId)
        };
        var send = Send(world, threadId, false);
        var stop = Stop(world, threadId);
        if (target == "unknown sandbox")
            send.SandboxId = stop.SandboxId = Guid.NewGuid();

        await Assert.ThrowsAsync<InvalidOperationException>(() => send.Execute(SandboxTestWorld.Administrator));
        await Assert.ThrowsAsync<InvalidOperationException>(() => stop.Execute(SandboxTestWorld.Administrator));

        Assert.Empty(_server.Calls);
    }

    [Fact]
    public async Task OnlyAdministratorsSendAndStop()
    {
        var world = await SandboxTestWorld.Create(interrupt: false);

        Assert.False(await Send(world, null, false).IsAuthorized(world.Agent));
        Assert.False(await Stop(world, Guid.NewGuid()).IsAuthorized(world.Agent));
    }

    private SendSandboxMessageCommand Send(SandboxTestWorld world, Guid? threadId, bool interrupt) =>
        new(world.Handler, _server, world.Projects)
        {
            ProjectId = world.ProjectId, SandboxId = world.SandboxId, ThreadId = threadId, Text = "Build it",
            Interrupt = interrupt
        };

    private StopSandboxSessionCommand Stop(SandboxTestWorld world, Guid threadId) =>
        new(_server, world.Projects)
        {
            ProjectId = world.ProjectId, SandboxId = world.SandboxId, ThreadId = threadId
        };

    private static async Task<Guid> SessionOf(SandboxTestWorld world, Executor agent, Guid sandboxId)
    {
        var threadId = Guid.NewGuid();
        await RecordCommentary(world, agent, sandboxId, threadId);
        return threadId;
    }

    private static Task RecordCommentary(SandboxTestWorld world, Executor agent, Guid sandboxId, Guid threadId) =>
        new RecordCodexCommentaryCommand(world.Handler)
        {
            ThreadId = new ThreadId(threadId), PromptId = new PromptId(Guid.NewGuid()), ItemId = "1", Text = "Checking"
        }.Execute(new Executor
        {
            Id = agent.Id,
            Permissions = [Permissions.MemoryWrite],
            SandboxSession = new SandboxSession(new ProjectId(world.ProjectId), new SandboxId(sandboxId))
        });
}
