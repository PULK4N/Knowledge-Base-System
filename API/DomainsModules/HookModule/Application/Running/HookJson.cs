using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using EventSourcing.Shared.Models;

namespace HookModule.Application.Running;

/// <summary>Turns events and state data into the JSON a script receives.</summary>
public static class HookJson
{
    private static readonly JsonSerializerOptions Options = new()
    {
        Converters = { new JsonStringEnumConverter(), new PlainValueConverterFactory() },
        ReferenceHandler = ReferenceHandler.IgnoreCycles
    };

    public static JsonNode Event(EventPayload payload)
    {
        var info = payload.EventExecutionInfo;
        return new JsonObject
        {
            // The same on every retry, so a receiver can recognise a repeated request.
            ["id"] = $"{info.AggregateId.Value}:{info.OrderNumber}",
            ["name"] = info.EventName,
            ["aggregateId"] = info.AggregateId.Value.ToString(),
            ["stateMachineId"] = info.StateMachineId,
            ["orderNumber"] = info.OrderNumber,
            ["timestamp"] = info.Timestamp.ToString("O"),
            ["executor"] = info.EventExecutor.Value.ToString(),
            ["data"] = Value(payload.EventData)
        };
    }

    public static JsonNode? Value(object value) => JsonSerializer.SerializeToNode(value, value.GetType(), Options);

    /// <summary>
    /// Writes ID and name structs such as AggregateId(Guid Value) and TopicName(string Name) as their
    /// plain value. That reads better in Lua, and System.Text.Json cannot use such a struct as a
    /// dictionary key on its own. Classes stay objects, so an event with one property keeps its name.
    /// </summary>
    private sealed class PlainValueConverterFactory : JsonConverterFactory
    {
        public override bool CanConvert(Type type) => ValueProperty(type) is not null;

        public override JsonConverter CreateConverter(Type type, JsonSerializerOptions options) =>
            (JsonConverter)Activator.CreateInstance(typeof(PlainValueConverter<>).MakeGenericType(type))!;
    }

    private static PropertyInfo? ValueProperty(Type type)
    {
        if (!type.IsValueType || type.Namespace?.StartsWith("System", StringComparison.Ordinal) != false)
            return null;
        var properties = type.GetProperties(BindingFlags.Public | BindingFlags.Instance);
        return properties is [var value]
               && (value.PropertyType == typeof(Guid) || value.PropertyType == typeof(string))
            ? value
            : null;
    }

    private sealed class PlainValueConverter<T> : JsonConverter<T>
    {
        private static readonly PropertyInfo Property = ValueProperty(typeof(T))!;

        public override T Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
            throw new NotSupportedException("Hook JSON is only written.");

        public override void Write(Utf8JsonWriter writer, T value, JsonSerializerOptions options) =>
            writer.WriteStringValue(Text(value));

        public override void WriteAsPropertyName(Utf8JsonWriter writer, T value, JsonSerializerOptions options) =>
            writer.WritePropertyName(Text(value) ?? string.Empty);

        private static string? Text(T value) => Property.GetValue(value)?.ToString();
    }
}
