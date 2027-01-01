using System.Text.Json;
using System.Text.Json.Nodes;
using ActionModule.Shared;
using ActionModule.Shared.Models;
using HookModule.Application.DTOs;
using HookModule.Application.Running;

namespace HookModule.Application.Commands;

/// <summary>Runs a script once with the given values. HTTP requests are really sent; nothing is saved or retried.</summary>
public sealed class TestLuaHookCommand(LuaHookRunner runner) : Command<LuaHookRunResult>
{
    public string Script { get; set; } = string.Empty;

    /// <summary>What the script receives as <c>event</c> and <c>state</c>.</summary>
    public JsonElement Event { get; set; }
    public JsonElement State { get; set; }

    public override Task<bool> IsAuthorized(Executor executor) => LuaHooks.CanManage(executor);

    protected override Task<LuaHookRunResult> ExecuteInternal(Executor executor) =>
        LuaHookRunner.Problem(Script) is { } problem
            ? Task.FromResult(new LuaHookRunResult(false, problem, 0, []))
            : runner.Run("Test", Script, ToNode(Event), ToNode(State), CancellationToken.None);

    private static JsonNode? ToNode(JsonElement value) =>
        value.ValueKind is JsonValueKind.Undefined or JsonValueKind.Null ? null : JsonNode.Parse(value.GetRawText());
}
