using System.Text.Json;

namespace MemoryModule.Domain.Models;

/// <summary>
/// What readers show of a tool call payload: the description the agent wrote
/// and the tool's input and response. Shared by the tool call projection and
/// the queries that read the aggregate state.
/// </summary>
public static class ToolCallPayload
{
    private static readonly JsonSerializerOptions PayloadOptions =
        new() { WriteIndented = true };
    private static readonly List<string> ShownProperties =
    [
        "tool_input",
        "tool_response"
    ];

    /// Reads the description the agent wrote for the invocation, which reads
    /// better in a list than the tool use id.
    public static string Description(JsonElement payload)
    {
        if (
            payload.ValueKind == JsonValueKind.Object
            && payload.TryGetProperty("tool_input", out var toolInput)
            && toolInput.ValueKind == JsonValueKind.Object
            && toolInput.TryGetProperty("description", out var description)
            && description.ValueKind == JsonValueKind.String
        )
            return description.GetString() ?? string.Empty;

        return string.Empty;
    }

    public static string ShownJson(JsonElement payload)
    {
        var shown = new Dictionary<string, JsonElement>();

        if (payload.ValueKind == JsonValueKind.Object)
        {
            foreach (var propertyName in ShownProperties)
            {
                if (payload.TryGetProperty(propertyName, out var value))
                    shown.Add(propertyName, value);
            }
        }

        return JsonSerializer.Serialize(shown, PayloadOptions);
    }
}
