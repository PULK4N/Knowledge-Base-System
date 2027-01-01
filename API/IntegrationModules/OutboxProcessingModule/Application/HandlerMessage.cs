using System.Text.Json;
using EventSourcing.Persistence.Models;

namespace OutboxProcessingModule.Application;

/// <summary>
/// The body of one broker message: a stored outbox row and the one projector or hook that must run
/// for it. <paramref name="HandlerName"/> is empty for a message sent before every handler got its
/// own message; such a message runs every handler of its event.
/// </summary>
public sealed record HandlerMessage(string HandlerName, SerializedPayloadMessage Row)
{
    public bool IsForEveryHandler => HandlerName.Length == 0;

    public static HandlerMessage Read(string body)
    {
        using var document = JsonDocument.Parse(body);
        if (document.RootElement.ValueKind != JsonValueKind.Object)
            throw new InvalidOperationException("The delivered body is not an outbox row.");

        var message = document.RootElement.TryGetProperty(nameof(HandlerName), out _)
            ? document.RootElement.Deserialize<HandlerMessage>()
            : new HandlerMessage(
                string.Empty, document.RootElement.Deserialize<SerializedPayloadMessage>()!);

        return message?.Row is null
            ? throw new InvalidOperationException("The delivered body is not an outbox row.")
            : message;
    }
}
