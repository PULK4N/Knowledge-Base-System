using System.Text.Json;
using ActionModule.Shared;
using ActionModule.Shared.Models;
using HookModule.Application.Commands;
using HookModule.Application.Persistence;
using HookModule.Application.Queries;
using HookModule.Application.Tests;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;

namespace HookModule.MCP.Tests;

public sealed class LuaHookMcpFunctionsTests
{
    private const string Script = "function run(event, state, config) log.info(event.name) end";

    [Theory]
    [InlineData("lua_hook_list", "", "")]
    [InlineData("lua_hook_get", "hookId", "")]
    [InlineData("lua_hook_event_list", "", "search")]
    [InlineData("lua_hook_create", "name,eventName,script", "isEnabled")]
    [InlineData("lua_hook_update", "hookId,name,eventName,script", "")]
    [InlineData("lua_hook_enable", "hookId", "")]
    [InlineData("lua_hook_disable", "hookId", "")]
    [InlineData("lua_hook_delete", "hookId", "")]
    [InlineData("lua_hook_test", "script", "event,state")]
    [InlineData("lua_hook_test_data_save", "hookId,event,state", "")]
    public void Each_tool_asks_only_for_what_the_agent_chooses(string name, string required, string optional)
    {
        var schema = Assert.Single(LuaHookMcpFunctions.Create(), tool => tool.Name == name).JsonSchema;
        var requiredNames = schema.TryGetProperty("required", out var values)
            ? values.EnumerateArray().Select(value => value.GetString()!).ToList()
            : [];

        Assert.Equal(Names(required), requiredNames);
        Assert.Equal(Names(required).Concat(Names(optional)),
            schema.GetProperty("properties").EnumerateObject().Select(property => property.Name));
    }

    [Fact]
    public async Task Administrator_agent_manages_and_tests_a_hook_with_json_arguments()
    {
        var services = Services(new LuaHookTestWorld(), LuaHookTestWorld.Administrator);

        var created = await Call(services, "lua_hook_create",
            new { name = "Notify", eventName = "LuaHookEdited", script = Script });
        Assert.True(created.GetProperty("isEnabled").GetBoolean());
        var hookId = created.GetProperty("id").GetGuid();
        await Call(services, "lua_hook_update",
            new { hookId, name = "Slack", eventName = "LuaHookEditedV1", script = Script });
        Assert.False((await Call(services, "lua_hook_disable", new { hookId })).GetProperty("isEnabled").GetBoolean());
        Assert.True((await Call(services, "lua_hook_enable", new { hookId })).GetProperty("isEnabled").GetBoolean());
        Assert.Equal("Slack", (await Call(services, "lua_hook_get", new { hookId })).GetProperty("name").GetString());
        Assert.Equal(1, (await Call(services, "lua_hook_list", new { })).GetArrayLength());
        var events = await Call(services, "lua_hook_event_list", new { search = "edit" });
        Assert.Equal("LuaHookEdited", Assert.Single(events.EnumerateArray()).GetProperty("family").GetString());

        var test = await Call(services, "lua_hook_test", new { script = Script, @event = new { name = "Custom" } });
        Assert.True(test.GetProperty("succeeded").GetBoolean());
        Assert.Equal("Custom", test.GetProperty("log")[0].GetProperty("message").GetString());

        await Call(services, "lua_hook_test_data_save",
            new { hookId, @event = new { name = "č" }, state = new { Open = true } });
        var saved = await Call(services, "lua_hook_get", new { hookId });
        Assert.Contains("\"name\": \"č\"", saved.GetProperty("testEvent").GetString());
        Assert.Contains("\"Open\": true", saved.GetProperty("testState").GetString());

        await Call(services, "lua_hook_delete", new { hookId });
        Assert.Equal(0, (await Call(services, "lua_hook_list", new { })).GetArrayLength());
    }

    [Fact]
    public async Task Another_agent_is_refused()
    {
        var world = new LuaHookTestWorld();
        var services = Services(world, new Executor { Id = new(Guid.NewGuid()) });

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => Call(services, "lua_hook_create",
            new { name = "Notify", eventName = "LuaHookEdited", script = Script }));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => Call(services, "lua_hook_test", new { script = Script }));

        Assert.Empty(world.Stream.Written);
        Assert.Empty(world.Logged);
    }

    private static ServiceProvider Services(LuaHookTestWorld world, Executor executor) =>
        new ServiceCollection()
            .AddSingleton(world.Hooks).AddSingleton(world.Events).AddSingleton(world.Runner)
            .AddSingleton<ILuaHookListRepository>(world)
            .AddTransient<CreateLuaHookCommand>().AddTransient<UpdateLuaHookCommand>()
            .AddTransient<SetLuaHookEnabledCommand>().AddTransient<DeleteLuaHookCommand>()
            .AddTransient<TestLuaHookCommand>().AddTransient<SaveLuaHookTestDataCommand>().AddTransient<ListLuaHooksQuery>()
            .AddTransient<GetLuaHookQuery>().AddTransient<ListHookEventsQuery>()
            .AddSingleton<IExecutorProvider>(new FixedExecutor(executor))
            .BuildServiceProvider();

    private static async Task<JsonElement> Call(IServiceProvider services, string tool, object arguments)
    {
        var function = LuaHookMcpFunctions.Create().Single(item => item.Name == tool);
        var values = JsonSerializer.SerializeToElement(arguments).EnumerateObject()
            .ToDictionary(property => property.Name, property => (object?)property.Value);
        return (JsonElement)(await function.InvokeAsync(new AIFunctionArguments(values) { Services = services }))!;
    }

    private static List<string> Names(string names) =>
        names.Split(',', StringSplitOptions.RemoveEmptyEntries).ToList();

    private sealed class FixedExecutor(Executor executor) : IExecutorProvider
    {
        public Task<Executor> GetExecutor() => Task.FromResult(executor);
    }
}
