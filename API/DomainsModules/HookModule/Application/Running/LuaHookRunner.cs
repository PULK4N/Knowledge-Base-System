using System.Diagnostics;
using System.Text.Json.Nodes;
using HookModule.Application.DTOs;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MoonSharp.Interpreter;
using SharedModule.Lua;

namespace HookModule.Application.Running;

/// <summary>Runs a hook's Lua once, for a real event and for a test alike.</summary>
public sealed class LuaHookRunner(
    IHttpClientFactory httpClients,
    IOptions<HooksOptions> options,
    ILogger<LuaHookRunner> logger)
{
    public const string HttpClientName = "lua-hooks";
    private const string FunctionName = "run";

    /// <summary>Saving only checks the script, so it never waits for the limit of a real run.</summary>
    private static readonly TimeSpan CheckLimit = TimeSpan.FromSeconds(1);

    /// <summary>Null when the script compiles and defines <c>run</c>; otherwise the reason.</summary>
    public static string? Problem(string luaScript)
    {
        try
        {
            return LuaSandbox.LoadFunction(
                LuaSandbox.Create(), luaScript, FunctionName, CheckLimit, CancellationToken.None).IsNil()
                ? "The Lua script must define a function named run(event, state, config)."
                : null;
        }
        catch (Exception error) when (error is InterpreterException or LuaTimeoutException)
        {
            return $"The Lua script does not compile: {Describe(error)}";
        }
    }

    /// <summary>Runs the script on its own thread, because Lua waits for its HTTP requests.</summary>
    public Task<LuaHookRunResult> Run(
        string hookName, string luaScript, JsonNode? eventJson, JsonNode? stateJson, CancellationToken cancellationToken) =>
        Task.Factory.StartNew(
            () => RunScript(hookName, luaScript, eventJson, stateJson, cancellationToken),
            cancellationToken, TaskCreationOptions.LongRunning, TaskScheduler.Default);

    private LuaHookRunResult RunScript(
        string hookName, string luaScript, JsonNode? eventJson, JsonNode? stateJson, CancellationToken cancellationToken)
    {
        var limit = options.Value.Timeout;
        var log = new List<LuaHookLogLine>();
        var stopwatch = Stopwatch.StartNew();
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        if (limit > TimeSpan.Zero)
            timeout.CancelAfter(limit);

        try
        {
            var script = LuaSandbox.Create();
            script.Globals["http"] = new LuaHttp(httpClients.CreateClient(HttpClientName), timeout.Token).CreateTable(script);
            script.Globals["log"] = LogTable(script, hookName, EventId(eventJson), log);

            var run = LuaSandbox.LoadFunction(script, luaScript, FunctionName, limit, timeout.Token);
            if (run.IsNil())
                throw new ScriptRuntimeException("The Lua script must define a function named run(event, state, config).");

            var config = new JsonObject(options.Value.Values.Select(
                pair => KeyValuePair.Create(pair.Key, (JsonNode?)JsonValue.Create(pair.Value))));
            LuaSandbox.Call(script, run,
                [LuaJson.ToLua(script, eventJson), LuaJson.ToLua(script, stateJson), LuaJson.ToLua(script, config)],
                limit, timeout.Token);
            return Result(null);
        }
        catch (InterpreterException error)
        {
            return Result(Describe(error));
        }
        catch (Exception error) when (error is LuaTimeoutException
                                      || error is OperationCanceledException && !cancellationToken.IsCancellationRequested)
        {
            return Result(Describe(new LuaTimeoutException(limit)));
        }

        LuaHookRunResult Result(string? error) =>
            new(error is null, error, Math.Round(stopwatch.Elapsed.TotalMilliseconds, 1), log);
    }

    private Table LogTable(Script script, string hookName, string eventId, List<LuaHookLogLine> lines)
    {
        return new Table(script)
        {
            ["info"] = Write(LogLevel.Information, "info"),
            ["warning"] = Write(LogLevel.Warning, "warning"),
            ["error"] = Write(LogLevel.Error, "error")
        };

        DynValue Write(LogLevel level, string name) => DynValue.NewCallback((_, arguments) =>
        {
            var message = string.Join(" ", arguments.GetArray().Select(Text));
            logger.Log(level, "Lua hook {HookName} for event {EventId}: {HookMessage}", hookName, eventId, message);
            lines.Add(new LuaHookLogLine(name, message));
            return DynValue.Nil;
        });
    }

    /// <summary>Tables are logged as JSON, because their Lua text is only an address.</summary>
    private static string Text(DynValue value) =>
        value.Type == DataType.Table ? LuaJson.FromLua(value)!.ToJsonString() : value.ToPrintString();

    private static string EventId(JsonNode? eventJson) =>
        (eventJson as JsonObject)?["id"]?.ToString() ?? "test";

    private static string Describe(Exception error) =>
        (error as InterpreterException)?.DecoratedMessage ?? error.Message;
}
