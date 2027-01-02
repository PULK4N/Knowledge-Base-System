using EventSourcing.Shared.Exceptions;
using EventSourcing.Shared.Interfaces;
using HookModule.Domain.Events;

namespace HookModule.Domain.Tests;

public sealed class LuaHookTests
{
    private static readonly LuaHookCreatedV1 Created = new("Notify", "AgentTaskCompleted", "function run() end", true);

    private readonly LuaHookTestStream _stream = new();

    [Fact]
    public async Task ReplayGivesTheLastSavedHook()
    {
        await _stream.Write(Created, new LuaHookEditedV1("Notify Slack", "AgentTaskCompletedV1", "-- new"),
            new LuaHookTestDataSavedV1("{}", "[]"), new LuaHookDisabledV1());

        var hook = await _stream.Replay();

        Assert.Equal(("Notify Slack", "AgentTaskCompletedV1", "-- new"), (hook.Name, hook.EventName, hook.Script));
        Assert.Equal(("{}", "[]"), (hook.TestEvent, hook.TestState));
        Assert.False(hook.IsEnabled);
        Assert.False(hook.IsDeleted);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task AHookCanBeTurnedOnAndOffAndDeleted(bool startsEnabled)
    {
        var hook = await _stream.Write(Created with { IsEnabled = startsEnabled });
        Assert.Equal(startsEnabled, hook.IsEnabled);

        IEvent toggle = startsEnabled ? new LuaHookDisabledV1() : new LuaHookEnabledV1();
        Assert.Equal(!startsEnabled, (await _stream.Write(toggle)).IsEnabled);
        Assert.True((await _stream.Write(new LuaHookDeletedV1())).IsDeleted);
    }

    public static TheoryData<IEvent[], IEvent, string> Refused() => new()
    {
        { [], Created with { Name = " " }, "Give the hook a name." },
        { [], Created with { Name = new string('a', 201) }, "at most 200" },
        { [], Created with { EventName = "" }, "Choose the event" },
        { [], Created with { Script = "" }, "Write the Lua" },
        { [ Created ], Created, "already exists" },
        { [ Created ], new LuaHookEditedV1("", "AgentTaskCompleted", "x"), "Give the hook a name." },
        { [ Created ], new LuaHookEnabledV1(), "already on" },
        { [ Created, new LuaHookDisabledV1() ], new LuaHookDisabledV1(), "already off" },
        { [ Created, new LuaHookDeletedV1() ], new LuaHookEditedV1("a", "b", "c"), "does not exist" },
        { [ Created, new LuaHookDeletedV1() ], new LuaHookTestDataSavedV1("{}", "{}"), "does not exist" },
        { [ Created, new LuaHookDeletedV1() ], new LuaHookDeletedV1(), "does not exist" }
    };

    [Theory]
    [MemberData(nameof(Refused))]
    public async Task AnInvalidChangeWritesNothing(IEvent[] before, IEvent change, string reason)
    {
        await _stream.Write(before);

        var error = await Assert.ThrowsAsync<EventValidationException>(() => _stream.Write(change));

        Assert.Contains(reason, error.Message);
        Assert.Equal(before.Length, _stream.Written.Count);
    }
}
