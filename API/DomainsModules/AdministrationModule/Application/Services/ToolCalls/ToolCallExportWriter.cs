using System.IO.Compression;
using System.Text.Json;
using AdministrationModule.Application.DTOs.ToolCalls;

namespace AdministrationModule.Application.Services.ToolCalls;

/// <summary>Writes tool call events as a zip with one JSON Lines file, one event per line.</summary>
public static class ToolCallExportWriter
{
    public const string EntryName = "tool-calls.jsonl";

    private static readonly byte[] NewLine = "\n"u8.ToArray();

    public static async Task Write(
        IAsyncEnumerable<ToolCallEventExportLine> lines,
        Stream destination,
        CancellationToken cancellationToken
    )
    {
        using var archive = new ZipArchive(
            destination,
            ZipArchiveMode.Create,
            leaveOpen: true
        );
        await using var entryStream = archive
            .CreateEntry(EntryName, CompressionLevel.Optimal)
            .Open();

        await foreach (var line in lines.WithCancellation(cancellationToken))
        {
            await using (var writer = new Utf8JsonWriter(entryStream))
                WriteLine(writer, line);

            await entryStream.WriteAsync(NewLine, cancellationToken);
        }
    }

    private static void WriteLine(
        Utf8JsonWriter writer,
        ToolCallEventExportLine line
    )
    {
        writer.WriteStartObject();
        writer.WriteString("aggregateId", line.AggregateId);
        writer.WriteNumber("orderNumber", line.OrderNumber);
        writer.WriteString(
            "timestamp",
            DateTime.SpecifyKind(line.Timestamp, DateTimeKind.Utc)
        );
        writer.WriteString("eventName", line.EventName);
        writer.WriteString("stateMachineId", line.StateMachineId);
        writer.WriteString("eventExecutor", line.EventExecutor);
        writer.WritePropertyName("data");
        writer.WriteRawValue(line.DataJson);
        writer.WriteEndObject();
    }
}
