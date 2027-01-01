using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using MoonSharp.Interpreter;

namespace SharedModule.Lua;

/// <summary>Converts between JSON and Lua values.</summary>
public static class LuaJson
{
    public static DynValue ToLua(Script script, JsonNode? node) =>
        node switch
        {
            null => DynValue.Nil,
            JsonObject obj => DynValue.NewTable(ObjectTable(script, obj)),
            JsonArray array => DynValue.NewTable(ArrayTable(script, array)),
            JsonValue value => ValueToLua(value),
            _ => DynValue.Nil
        };

    /// <summary>
    /// A table with the keys 1 to n becomes an array and any other table an object. Lua cannot tell
    /// an empty list from an empty object, so an empty table becomes an object.
    /// </summary>
    public static JsonNode? FromLua(DynValue value) => FromLua(value, 0);

    private const int MaxDepth = 64;

    private static JsonNode? FromLua(DynValue value, int depth)
    {
        if (depth > MaxDepth)
            throw new ScriptRuntimeException("The table is nested too deeply, or contains itself, and cannot become JSON.");

        switch (value.Type)
        {
            case DataType.Nil or DataType.Void:
                return null;
            case DataType.Boolean:
                return JsonValue.Create(value.Boolean);
            case DataType.String:
                return JsonValue.Create(value.String);
            case DataType.Number:
                return NumberToJson(value.Number);
            case DataType.Table:
                return TableToJson(value.Table, depth);
            default:
                throw new ScriptRuntimeException($"A {value.Type.ToLuaTypeString()} cannot become JSON.");
        }
    }

    private static JsonNode NumberToJson(double number)
    {
        if (!double.IsFinite(number))
            throw new ScriptRuntimeException("An infinite or undefined number cannot become JSON.");
        // Lua has only doubles; whole numbers are written without a decimal point.
        return number == Math.Floor(number) && Math.Abs(number) < 1e15
            ? JsonValue.Create((long)number)
            : JsonValue.Create(number);
    }

    private static JsonNode TableToJson(Table table, int depth)
    {
        var pairs = table.Pairs.Where(pair => pair.Value.IsNotNil()).ToList();
        if (pairs.Count > 0 && table.Length == pairs.Count)
        {
            var array = new JsonArray();
            for (var index = 1; index <= table.Length; index++)
                array.Add(FromLua(table.Get(index), depth + 1));
            return array;
        }

        var obj = new JsonObject();
        foreach (var pair in pairs)
            obj[KeyToJson(pair.Key)] = FromLua(pair.Value, depth + 1);
        return obj;
    }

    private static string KeyToJson(DynValue key) => key.Type switch
    {
        DataType.String => key.String,
        DataType.Number => key.Number.ToString(CultureInfo.InvariantCulture),
        _ => throw new ScriptRuntimeException("A table key must be text or a number to become JSON.")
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

    private static DynValue ValueToLua(JsonValue value) => value.GetValueKind() switch
    {
        JsonValueKind.String => DynValue.NewString(value.GetValue<string>()),
        JsonValueKind.Number => DynValue.NewNumber(double.Parse(value.ToJsonString(), CultureInfo.InvariantCulture)),
        JsonValueKind.True => DynValue.True,
        JsonValueKind.False => DynValue.False,
        _ => DynValue.Nil
    };
}
