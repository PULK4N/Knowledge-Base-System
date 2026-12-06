using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Nodes;
using Json.Schema;
using MoonSharp.Interpreter;

namespace ProjectModule.Application.HostActions;

/// <summary>
/// Checks a host action's arguments against its JSON Schema and runs its Lua <c>build</c>
/// function in a sandbox: no io, os, load or file access, and a time limit.
/// </summary>
public static class HostActionScriptEngine
{
    public static readonly IReadOnlyList<string> Shells = ["bash", "pwsh"];

    private const CoreModules SandboxModules =
        CoreModules.Preset_HardSandbox & ~CoreModules.LoadMethods;

    private static readonly TimeSpan TimeLimit = TimeSpan.FromSeconds(1);

    /// <summary>Null when the schema parses and the script defines <c>build</c>; otherwise the reason.</summary>
    public static string? CheckDefinition(string argsSchema, string luaScript)
    {
        try
        {
            JsonSchema.FromText(argsSchema);
        }
        catch (Exception error) when (error is JsonException or JsonSchemaException or ArgumentException or InvalidOperationException)
        {
            return $"The arguments schema is not valid JSON Schema: {error.Message}";
        }

        try
        {
            var script = CreateScript();
            script.DoString(luaScript);
            return script.Globals.Get("build").Type == DataType.Function
                ? null
                : "The Lua script must define a function named build(args, ctx).";
        }
        catch (InterpreterException error)
        {
            return $"The Lua script does not compile: {error.DecoratedMessage ?? error.Message}";
        }
    }

    public static HostActionBuild Build(
        string argsSchema,
        string luaScript,
        string argsJson,
        HostActionContext context
    )
    {
        JsonNode? args;
        try
        {
            args = JsonNode.Parse(string.IsNullOrWhiteSpace(argsJson) ? "{}" : argsJson);
        }
        catch (JsonException error)
        {
            return HostActionBuild.Rejected($"The arguments are not valid JSON: {error.Message}");
        }

        using var document = JsonDocument.Parse(args?.ToJsonString() ?? "null");
        var evaluation = JsonSchema.FromText(argsSchema).Evaluate(
            document.RootElement,
            new EvaluationOptions { OutputFormat = OutputFormat.List }
        );
        if (!evaluation.IsValid)
            return HostActionBuild.Rejected("The arguments do not match the action's schema: " + Describe(evaluation));

        try
        {
            return RunBuild(luaScript, args, context);
        }
        catch (InterpreterException error)
        {
            return HostActionBuild.Rejected($"The action's Lua script failed: {error.DecoratedMessage ?? error.Message}");
        }
    }

    public static string QuoteBash(string value) =>
        "'" + value.Replace("'", "'\\''") + "'";

    public static string QuotePwsh(string value) =>
        "'" + value.Replace("'", "''") + "'";

    private static HostActionBuild RunBuild(string luaScript, JsonNode? args, HostActionContext context)
    {
        var script = CreateScript();
        script.DoString(luaScript);

        var coroutine = script.CreateCoroutine(script.Globals.Get("build")).Coroutine;
        coroutine.AutoYieldCounter = 1000;

        var stopwatch = Stopwatch.StartNew();
        var result = coroutine.Resume(ToLua(script, args), ContextTable(script, context));
        while (result.Type == DataType.YieldRequest || coroutine.State == CoroutineState.Suspended)
        {
            if (stopwatch.Elapsed > TimeLimit)
                return HostActionBuild.Rejected("The action's Lua script ran longer than one second.");
            result = coroutine.Resume();
        }

        return Read(result);
    }

    private static HostActionBuild Read(DynValue result)
    {
        var values = result.Type == DataType.Tuple ? result.Tuple : [result];
        var first = values.Length > 0 ? values[0] : DynValue.Nil;

        if (first.Type is DataType.Nil or DataType.Void)
        {
            var reason = values.Length > 1 && values[1].Type == DataType.String
                ? values[1].String
                : "The action turned the request down.";
            return HostActionBuild.Rejected(reason);
        }

        if (first.Type != DataType.Table)
            return HostActionBuild.Rejected("The action's build function must return a table { shell, script }.");

        var shell = first.Table.Get("shell");
        var text = first.Table.Get("script");
        if (shell.Type != DataType.String || !Shells.Contains(shell.String))
            return HostActionBuild.Rejected("The action's build function must return shell = \"bash\" or \"pwsh\".");
        if (text.Type != DataType.String || string.IsNullOrWhiteSpace(text.String))
            return HostActionBuild.Rejected("The action's build function must return a non-empty script.");

        return new HostActionBuild(shell.String, text.String, null);
    }

    private static Script CreateScript()
    {
        var script = new Script(SandboxModules);
        script.Globals["quote_bash"] = (Func<string, string>)QuoteBash;
        script.Globals["quote_pwsh"] = (Func<string, string>)QuotePwsh;
        return script;
    }

    private static DynValue ContextTable(Script script, HostActionContext context)
    {
        var table = new Table(script);
        table["os"] = context.Os;
        table["repoPath"] = context.RepoPath;
        table["projectId"] = context.ProjectId.ToString();
        table["agentId"] = context.AgentId.ToString();
        table["sessionId"] = context.SessionId.ToString();
        table["actionId"] = context.ActionId.ToString();
        table["actionName"] = context.ActionName;
        return DynValue.NewTable(table);
    }

    private static DynValue ToLua(Script script, JsonNode? node) =>
        node switch
        {
            null => DynValue.Nil,
            JsonObject obj => DynValue.NewTable(ObjectTable(script, obj)),
            JsonArray array => DynValue.NewTable(ArrayTable(script, array)),
            JsonValue value => ValueToLua(value),
            _ => DynValue.Nil
        };

    private static Table ObjectTable(Script script, JsonObject obj)
    {
        var table = new Table(script);
        foreach (var (key, value) in obj)
            table.Set(key, ToLua(script, value));
        return table;
    }

    private static Table ArrayTable(Script script, JsonArray array)
    {
        var table = new Table(script);
        for (var index = 0; index < array.Count; index++)
            table.Set(index + 1, ToLua(script, array[index]));
        return table;
    }

    private static DynValue ValueToLua(JsonValue value)
    {
        var element = value.GetValue<JsonElement>();
        return element.ValueKind switch
        {
            JsonValueKind.String => DynValue.NewString(element.GetString()),
            JsonValueKind.Number => DynValue.NewNumber(element.GetDouble()),
            JsonValueKind.True => DynValue.True,
            JsonValueKind.False => DynValue.False,
            _ => DynValue.Nil
        };
    }

    private static string Describe(EvaluationResults evaluation) =>
        string.Join(
            "; ",
            (evaluation.Details ?? [])
                .Where(detail => detail.Errors is { Count: > 0 })
                .SelectMany(detail => detail.Errors!.Select(error => $"{detail.InstanceLocation}: {error.Value}"))
                .DefaultIfEmpty("invalid")
        );
}
