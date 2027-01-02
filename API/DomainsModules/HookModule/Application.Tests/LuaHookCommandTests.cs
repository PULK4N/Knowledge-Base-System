using System.Text.Json;
using ActionModule.Shared;
using ActionModule.Shared.Models;
using HookModule.Application.Commands;
using HookModule.Application.DTOs;
using HookModule.Application.Queries;

namespace HookModule.Application.Tests;

public sealed class LuaHookCommandTests
{
    private const string Script = "function run(event, state, config) log.info(event.name, state.Count) end";

    private readonly LuaHookTestWorld _world = new();

    [Fact]
    public async Task AHookIsCreatedChangedTurnedOffAndDeleted()
    {
        var created = await Create(" Notify ", "LuaHookEdited", Script).Execute(LuaHookTestWorld.Administrator);
        Assert.Equal(("Notify", "LuaHookEdited", Script, true),
            (created.Name, created.EventName, created.Script, created.IsEnabled));

        var changed = await new UpdateLuaHookCommand(_world.Hooks)
            { Id = created.Id, Name = "Slack", EventName = "LuaHookEditedV1", Script = Script }
            .Execute(LuaHookTestWorld.Administrator);
        Assert.Equal(("Slack", "LuaHookEditedV1"), (changed.Name, changed.EventName));

        await new SetLuaHookEnabledCommand(_world.Hooks) { Id = created.Id, IsEnabled = false }
            .Execute(LuaHookTestWorld.Administrator);
        var read = await new GetLuaHookQuery(_world.Hooks) { Id = created.Id }.Execute(LuaHookTestWorld.Administrator);
        Assert.False(read.IsEnabled);
        Assert.Single(await new ListLuaHooksQuery(_world).Execute(LuaHookTestWorld.Administrator));

        await new DeleteLuaHookCommand(_world.Hooks) { Id = created.Id }.Execute(LuaHookTestWorld.Administrator);
        await Assert.ThrowsAsync<KeyNotFoundException>(() =>
            new GetLuaHookQuery(_world.Hooks) { Id = created.Id }.Execute(LuaHookTestWorld.Administrator));
    }

    [Theory]
    [InlineData("NoSuchEvent", Script, "no event or event family")]
    [InlineData("LuaHookEdited", "local x = 1", "must define a function named run")]
    public async Task AnUnknownEventOrABrokenScriptIsNotSaved(string eventName, string script, string reason)
    {
        var error = await Assert.ThrowsAsync<InvalidOperationException>(
            () => Create("Notify", eventName, script).Execute(LuaHookTestWorld.Administrator));

        Assert.Contains(reason, error.Message);
        Assert.Empty(_world.Stream.Written);
    }

    [Fact]
    public async Task ATestRunsTheScriptWithTheGivenValuesAndSavesNothing()
    {
        var result = await new TestLuaHookCommand(_world.Runner)
        {
            Script = Script,
            Event = JsonSerializer.SerializeToElement(new { name = "Custom" }),
            State = JsonSerializer.SerializeToElement(new { Count = 3 })
        }.Execute(LuaHookTestWorld.Administrator);

        Assert.True(result.Succeeded, result.Error);
        Assert.Equal(new LuaHookLogLine("info", "Custom 3"), Assert.Single(result.Log));
        Assert.Empty(_world.Stream.Written);
    }

    [Fact]
    public async Task TestDataIsSavedOnItsOwnAndStaysWhenTheHookIsEdited()
    {
        const string text = "{ \"id\": 1 }";
        var hook = await Create("Notify", "LuaHookEdited", Script).Execute(LuaHookTestWorld.Administrator);

        await Save(text, "{}").Execute(LuaHookTestWorld.Administrator);
        var edited = await new UpdateLuaHookCommand(_world.Hooks)
            { Id = hook.Id, Name = "Slack", EventName = "LuaHookEdited", Script = Script }
            .Execute(LuaHookTestWorld.Administrator);

        Assert.Equal((text, "{}"), (edited.TestEvent, edited.TestState));
        var written = _world.Stream.Written.Count;
        var error = await Assert.ThrowsAsync<InvalidOperationException>(
            () => Save("{}", "{").Execute(LuaHookTestWorld.Administrator));
        Assert.Equal("The test state is not valid JSON.", error.Message);
        Assert.Equal(written, _world.Stream.Written.Count);

        SaveLuaHookTestDataCommand Save(string testEvent, string testState) =>
            new(_world.Hooks) { Id = hook.Id, TestEvent = testEvent, TestState = testState };
    }

    [Fact]
    public async Task EventsAreListedByFamilyWithTheirVersions()
    {
        var events = await new ListHookEventsQuery(_world.Events).Execute(LuaHookTestWorld.Administrator);

        Assert.Equal(
            ["LuaHookCreated", "LuaHookDeleted", "LuaHookDisabled", "LuaHookEdited", "LuaHookEnabled",
                "LuaHookTestDataSaved"],
            events.Select(hookEvent => hookEvent.Family));
        Assert.Equal(["LuaHookEditedV1"], events.Single(hookEvent => hookEvent.Family == "LuaHookEdited").Versions);
    }

    [Fact]
    public async Task OnlyAnAdministratorMayReadOrChangeHooks()
    {
        var agent = new Executor { Id = new(Guid.NewGuid()) };
        List<Func<Executor, Task<bool>>> checks =
        [
            new CreateLuaHookCommand(null!).IsAuthorized, new UpdateLuaHookCommand(null!).IsAuthorized,
            new SetLuaHookEnabledCommand(null!).IsAuthorized, new DeleteLuaHookCommand(null!).IsAuthorized,
            new TestLuaHookCommand(null!).IsAuthorized, new SaveLuaHookTestDataCommand(null!).IsAuthorized,
            new ListLuaHooksQuery(null!).IsAuthorized,
            new GetLuaHookQuery(null!).IsAuthorized, new ListHookEventsQuery(null!).IsAuthorized
        ];

        foreach (var check in checks)
        {
            Assert.False(await check(agent));
            Assert.True(await check(LuaHookTestWorld.Administrator));
        }
    }

    private CreateLuaHookCommand Create(string name, string eventName, string script) =>
        new(_world.Hooks) { Name = name, EventName = eventName, Script = script, IsEnabled = true };
}
