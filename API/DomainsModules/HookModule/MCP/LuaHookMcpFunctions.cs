using System.ComponentModel;
using System.Text.Encodings.Web;
using System.Text.Json;
using ActionModule.Shared;
using ActionModule.Shared.Models;
using HookModule.Application.Commands;
using HookModule.Application.DTOs;
using HookModule.Application.Queries;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;

namespace HookModule.MCP;

/// <summary>Lua hooks for administrator agents; the commands and queries refuse everyone else.</summary>
public static class LuaHookMcpFunctions
{
    /// <summary>The Hooks page shows the saved JSON as it is, so keep it readable.</summary>
    private static readonly JsonSerializerOptions Indented = new()
    {
        WriteIndented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    private const string ScriptRules =
        " The script defines run(event, state, config). event has id, name, aggregateId, stateMachineId, orderNumber, "
        + "timestamp, executor and data; state is the aggregate's state right after the event; config holds the values "
        + "the administrator set for hooks. http.request({ method, url, headers, json or body }) returns status, headers "
        + "and body. log.info, log.warning and log.error write to the API log. Call error(\"reason\") to fail the run; a "
        + "failed run is tried 5 times, so a request can be sent more than once. event.id stays the same on every try. "
        + "There is no database, file or operating system access.";
    private const string EventRules =
        " eventName is an exact version, such as AgentTaskCompletedV1, or a family, such as AgentTaskCompleted, which "
        + "includes later versions; lua_hook_event_list lists them.";

    public static List<AIFunction> Create() =>
    [
        Create(List, "lua_hook_list", "Lists the Lua hooks that run on backend events, without their scripts, last changed first."),
        Create(Get, "lua_hook_get", "Gets one Lua hook with its script and its saved test event and state, which are JSON text."),
        Create(ListEvents, "lua_hook_event_list",
            "Lists the backend events a Lua hook can run on, by family with its versions. Filter by text to keep the list short."),
        Create(Add, "lua_hook_create",
            "Creates a Lua hook that runs after a backend event is saved. It takes effect at once unless isEnabled is false."
            + EventRules + ScriptRules),
        Create(Update, "lua_hook_update",
            "Replaces a Lua hook's name, event and script. Waiting retries use the new script." + EventRules + ScriptRules),
        Create(Enable, "lua_hook_enable", "Turns a Lua hook on for events saved from now on."),
        Create(Disable, "lua_hook_disable", "Turns a Lua hook off; its waiting retries are skipped."),
        Create(Delete, "lua_hook_delete", "Deletes a Lua hook."),
        Create(Test, "lua_hook_test",
            "Runs a Lua script once with the event and state you give, and returns its error and log lines. HTTP requests "
            + "are really sent; nothing is saved or tried again." + ScriptRules),
        Create(SaveTestData, "lua_hook_test_data_save",
            "Saves the event and state to test a Lua hook with, in place of the ones saved before. lua_hook_get returns them.")
    ];

    private static AIFunction Create(Delegate method, string name, string description) =>
        AIFunctionFactory.Create(method, new AIFunctionFactoryOptions { Name = name, Description = description });

    private static Task<List<LuaHookListItemDto>> List(IServiceProvider services) =>
        Execute(services, services.GetRequiredService<ListLuaHooksQuery>());

    private static Task<LuaHookDto> Get(IServiceProvider services, Guid hookId)
    {
        var query = services.GetRequiredService<GetLuaHookQuery>();
        query.Id = hookId;
        return Execute(services, query);
    }

    private static async Task<List<HookEventDto>> ListEvents(
        IServiceProvider services, [Description("Text in the event's name.")] string? search = null)
    {
        var events = await Execute(services, services.GetRequiredService<ListHookEventsQuery>());
        return events
            .Where(hookEvent => string.IsNullOrWhiteSpace(search)
                || hookEvent.Family.Contains(search.Trim(), StringComparison.OrdinalIgnoreCase))
            .ToList();
    }

    private static Task<LuaHookDto> Add(
        IServiceProvider services, string name, string eventName, string script, bool isEnabled = true)
    {
        var command = services.GetRequiredService<CreateLuaHookCommand>();
        command.Name = name;
        command.EventName = eventName;
        command.Script = script;
        command.IsEnabled = isEnabled;
        return Execute(services, command);
    }

    private static Task<LuaHookDto> Update(
        IServiceProvider services, Guid hookId, string name, string eventName, string script)
    {
        var command = services.GetRequiredService<UpdateLuaHookCommand>();
        command.Id = hookId;
        command.Name = name;
        command.EventName = eventName;
        command.Script = script;
        return Execute(services, command);
    }

    private static Task<LuaHookDto> Enable(IServiceProvider services, Guid hookId) => SetEnabled(services, hookId, true);

    private static Task<LuaHookDto> Disable(IServiceProvider services, Guid hookId) => SetEnabled(services, hookId, false);

    private static Task<LuaHookDto> Delete(IServiceProvider services, Guid hookId)
    {
        var command = services.GetRequiredService<DeleteLuaHookCommand>();
        command.Id = hookId;
        return Execute(services, command);
    }

    private static Task<LuaHookRunResult> Test(
        IServiceProvider services,
        string script,
        [Description("JSON the script receives as event.")] JsonElement? @event = null,
        [Description("JSON the script receives as state.")] JsonElement? state = null)
    {
        var command = services.GetRequiredService<TestLuaHookCommand>();
        command.Script = script;
        command.Event = @event ?? default;
        command.State = state ?? default;
        return Execute(services, command);
    }

    private static Task<LuaHookDto> SaveTestData(
        IServiceProvider services,
        Guid hookId,
        [Description("JSON for the script's event.")] JsonElement @event,
        [Description("JSON for the script's state.")] JsonElement state)
    {
        var command = services.GetRequiredService<SaveLuaHookTestDataCommand>();
        command.Id = hookId;
        command.TestEvent = JsonSerializer.Serialize(@event, Indented);
        command.TestState = JsonSerializer.Serialize(state, Indented);
        return Execute(services, command);
    }

    private static Task<LuaHookDto> SetEnabled(IServiceProvider services, Guid hookId, bool isEnabled)
    {
        var command = services.GetRequiredService<SetLuaHookEnabledCommand>();
        command.Id = hookId;
        command.IsEnabled = isEnabled;
        return Execute(services, command);
    }

    private static async Task<T> Execute<T>(IServiceProvider services, IAction<T> action) =>
        await action.Execute(await services.GetRequiredService<IExecutorProvider>().GetExecutor());
}
