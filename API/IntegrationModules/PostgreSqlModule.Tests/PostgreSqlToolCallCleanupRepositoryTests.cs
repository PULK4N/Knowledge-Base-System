using EventSourcing.Persistence.Models;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace PostgreSqlModule.Tests;

public sealed class PostgreSqlToolCallCleanupRepositoryTests
{
    private static readonly DateTime Before =
        new(2026, 10, 31, 23, 0, 0, DateTimeKind.Utc);

    private static readonly Guid MemoryId =
        Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");

    [PostgreSqlFact]
    public async Task Export_holds_exactly_the_tool_call_events_before_the_cutoff()
    {
        await using var database = await TemporaryPostgreSqlDatabase.Create();
        await Seed(database);
        await using var dbContext = database.CreateDbContext();
        var repository = new PostgreSqlToolCallCleanupRepository(dbContext);

        var lines = new List<AdministrationModule.Application.DTOs.ToolCalls.ToolCallEventExportLine>();
        await foreach (var line in repository.ReadToolCallEvents(Before, CancellationToken.None))
            lines.Add(line);

        Assert.Equal([2u, 1u], lines.Select(line => line.OrderNumber));
        Assert.Equal(
            ["CodexToolCallRecordedV1", "ClaudeToolCallRecordedV1"],
            lines.Select(line => line.EventName)
        );
        Assert.Equal("{\"toolName\": \"shell\"}", lines[0].DataJson);
    }

    [PostgreSqlFact]
    public async Task Delete_removes_old_tool_calls_and_sent_outbox_rows_and_keeps_the_rest()
    {
        await using var database = await TemporaryPostgreSqlDatabase.Create();
        await Seed(database);
        await using var dbContext = database.CreateDbContext();
        var repository = new PostgreSqlToolCallCleanupRepository(dbContext);

        var counts = await repository.Delete(Before, CancellationToken.None);
        var freedBytes = await repository.Compact(CancellationToken.None);

        Assert.Equal(2, counts.DeletedEvents);
        Assert.Equal(1, counts.DeletedToolCallEntries);
        Assert.Equal(2, counts.DeletedOutboxRows);
        Assert.True(freedBytes >= 0);
        await using var check = database.CreateDbContext();
        Assert.Equal(
            [
                (3u, "ClaudeToolCallRecordedV1"),
                (4u, "MemoryPromptRecordedV1")
            ],
            (await check.SerializedEventPayload
                .OrderBy(row => row.OrderNumber)
                .ToListAsync())
                .Select(row => (row.OrderNumber, row.EventName))
        );
        Assert.Equal(
            [1],
            await check.Set<MemoryToolCallEntry>()
                .Select(entry => entry.ToolCallIndex)
                .ToListAsync()
        );
        Assert.Equal(
            [MessageStatus.New, MessageStatus.Reading, MessageStatus.Error],
            await check.SerializedPayloadMessage
                .OrderBy(message => message.Id)
                .Select(message => message.Status)
                .ToListAsync()
        );
    }

    private static async Task Seed(TemporaryPostgreSqlDatabase database)
    {
        await using var dbContext = database.CreateDbContext();
        dbContext.SerializedEventPayload.AddRange(
            Event(1, "ClaudeToolCallRecordedV1", Before.AddDays(-1), "{\"toolName\": \"Bash\"}"),
            Event(2, "CodexToolCallRecordedV1", Before.AddDays(-2), "{\"toolName\": \"shell\"}"),
            Event(3, "ClaudeToolCallRecordedV1", Before, "{\"toolName\": \"Read\"}"),
            Event(4, "MemoryPromptRecordedV1", Before.AddDays(-3), "{}")
        );
        dbContext.Set<MemoryToolCallEntry>().AddRange(
            ToolCallEntry(0, Before.AddSeconds(-1)),
            ToolCallEntry(1, Before)
        );
        dbContext.SerializedPayloadMessage.AddRange(
            Message(MessageStatus.Sent),
            Message(MessageStatus.New),
            Message(MessageStatus.Reading),
            Message(MessageStatus.Error),
            Message(MessageStatus.Sent)
        );
        await dbContext.SaveChangesAsync();
    }

    private static SerializedEventPayload Event(
        uint orderNumber,
        string eventName,
        DateTime timestamp,
        string dataJson
    ) =>
        new()
        {
            AggregateId = MemoryId,
            OrderNumber = orderNumber,
            Timestamp = timestamp,
            EventExecutor = Guid.Parse("11111111-1111-1111-1111-111111111111"),
            EventName = eventName,
            StateMachineId = "memory-state-machine",
            SerializedJsonData = dataJson
        };

    private static MemoryToolCallEntry ToolCallEntry(
        int toolCallIndex,
        DateTime timestamp
    ) =>
        new()
        {
            MemoryAggregateId = MemoryId,
            PromptId = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb"),
            ToolCallIndex = toolCallIndex,
            ThreadId = Guid.Parse("cccccccc-cccc-cccc-cccc-cccccccccccc"),
            Timestamp = timestamp,
            ToolName = "Bash",
            ToolUseId = $"tool-{toolCallIndex}",
            Description = "ls",
            PayloadJson = "{}",
            InputText = "ls",
            OutputText = "file"
        };

    private static SerializedPayloadMessage Message(MessageStatus status) =>
        new()
        {
            AggregateId = MemoryId,
            SerializedEventExecutionInfo = "{}",
            SerializedEventData = "{}",
            Status = status
        };
}
