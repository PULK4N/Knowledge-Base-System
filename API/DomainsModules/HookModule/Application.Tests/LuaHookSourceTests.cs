using EventSourcing.Shared.Models;
using HookModule.Application.Running;
using HookModule.Domain.Events;

namespace HookModule.Application.Tests;

/// <summary>Uses the hook events themselves as the events that hooks run on.</summary>
public sealed class LuaHookSourceTests
{
    private const string Post =
        "function run(event, state, config) http.request({ method = 'POST', url = config.url, body = state.Name }) end";

    private readonly LuaHookTestWorld _world = new();

    [Theory]
    [InlineData("LuaHookEdited", true, true)]
    [InlineData("LuaHookEditedV1", true, true)]
    [InlineData("LuaHookEdited", false, false)]
    [InlineData("LuaHookCreated", true, false)]
    [InlineData("LuaHookEditedV2", true, false)]
    public async Task AnEventStartsTheEnabledHooksOfItsVersionAndFamily(string hookEvent, bool isEnabled, bool starts)
    {
        await _world.Stream.Write(new LuaHookCreatedV1("Notify", hookEvent, Post, isEnabled));
        var edited = await Edit("First");

        var names = await _world.Source().GetHookNames(edited.EventExecutionInfo, CancellationToken.None);

        Assert.Equal(starts ? [LuaHookSource.NamePrefix + _world.Stream.Id.Value] : [], names);
    }

    [Fact]
    public async Task ARetryGetsTheStateRightAfterItsEventAndTheLatestScript()
    {
        await _world.Stream.Write(new LuaHookCreatedV1("Notify", "LuaHookEdited", "function run() error('old') end", true));
        var first = await Edit("First", "function run() error('old') end");
        await Edit("Second");

        var hook = await Find(first);
        await hook!.Execute(first);

        Assert.Equal("First", Assert.Single(_world.Requests).Body);
    }

    [Fact]
    public async Task AFailedRunFailsTheDeliveryAndNamesTheHook()
    {
        await _world.Stream.Write(new LuaHookCreatedV1("Notify", "LuaHookEdited", Post, true));
        var edited = await Edit("Broken", "function run() error('boom') end");

        var hook = await Find(edited);
        var error = await Assert.ThrowsAsync<LuaHookFailedException>(() => hook!.Execute(edited));

        Assert.Contains("'Broken'", error.Message);
        Assert.Contains("boom", error.Message);
    }

    [Theory]
    [InlineData("disabled")]
    [InlineData("deleted")]
    [InlineData("moved")]
    public async Task AWaitingMessageIsSkippedWhenTheHookNoLongerApplies(string change)
    {
        await _world.Stream.Write(new LuaHookCreatedV1("Notify", "LuaHookEdited", Post, true));
        var edited = await Edit("First");
        await _world.Stream.Write(change switch
        {
            "disabled" => new LuaHookDisabledV1(),
            "deleted" => new LuaHookDeletedV1(),
            _ => new LuaHookEditedV1("Notify", "LuaHookCreated", Post)
        });

        Assert.Null(await Find(edited));
    }

    [Theory]
    [InlineData("AgentTaskQueueHook")]
    [InlineData("LuaHook:not-an-id")]
    public async Task AnotherHookNameIsNotALuaHook(string name)
    {
        await _world.Stream.Write(new LuaHookCreatedV1("Notify", "LuaHookEdited", Post, true));

        Assert.Null(await _world.Source().Find(name, await Edit("First"), CancellationToken.None));
    }

    private Task<EventSourcing.Shared.Interfaces.IEventHook?> Find(EventPayload payload) =>
        _world.Source().Find(LuaHookSource.NamePrefix + _world.Stream.Id.Value, payload, CancellationToken.None);

    private async Task<EventPayload> Edit(string name, string script = Post)
    {
        var eventName = (await _world.Stream.Replay()).EventName;
        await _world.Stream.Write(new LuaHookEditedV1(name, eventName, script));
        return _world.Stream.Written[^1];
    }
}
