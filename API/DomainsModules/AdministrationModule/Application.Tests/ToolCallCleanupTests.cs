using System.IO.Compression;
using System.Runtime.CompilerServices;
using System.Text.Json;
using ActionModule.Shared.Models;
using AdministrationModule.Application.Commands.ToolCalls;
using AdministrationModule.Application.DTOs.ToolCalls;
using AdministrationModule.Application.Persistence.ToolCalls;
using AdministrationModule.Application.Queries.ToolCalls;
using AdministrationModule.Application.Services.ToolCalls;
using EventSourcing.Shared.Models;
using Microsoft.Extensions.Caching.Memory;
using Xunit;

namespace AdministrationModule.Application.Tests;

public sealed class ToolCallCleanupTests
{
    private static readonly DateTime Before =
        new(2026, 10, 31, 23, 0, 0, DateTimeKind.Utc);

    private static readonly Guid AggregateId =
        Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Only_the_administrator_may_export_or_delete(bool delete)
    {
        var repository = new StubToolCallCleanupRepository([]);
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var executor = CreateExecutor(isAdministrator: false);

        Task action = delete
            ? new DeleteToolCallEventsCommand(repository, cache) { Before = Before }
                .Execute(executor)
            : new ExportToolCallEventsQuery(repository) { Before = Before }
                .Execute(executor);

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => action);
        Assert.Empty(repository.Calls);
    }

    [Fact]
    public async Task Delete_deletes_then_clears_the_cache_then_compacts()
    {
        using var cache = new MemoryCache(new MemoryCacheOptions());
        cache.Set("stateInfo:memory", "cached state");
        var repository = new StubToolCallCleanupRepository([])
        {
            OnCall = call => WithCacheState(call, cache)
        };
        var command = new DeleteToolCallEventsCommand(repository, cache)
        {
            Before = Before
        };

        var result = await command.Execute(CreateExecutor(isAdministrator: true));

        Assert.Equal(
            ["Delete 2026-10-31T23:00:00Z cached", "Compact cleared"],
            repository.Calls
        );
        Assert.Equal(new ToolCallCleanupResult(3, 2, 7, 4096), result);
    }

    [Fact]
    public async Task Export_writes_one_jsonl_line_per_event_with_nested_data()
    {
        var repository = new StubToolCallCleanupRepository(
            [
                CreateLine(1, "ClaudeToolCallRecordedV1", "{\"toolName\":\"Bash\"}"),
                CreateLine(2, "CodexToolCallRecordedV1", "{\"toolName\":\"shell\"}")
            ]
        );
        var query = new ExportToolCallEventsQuery(repository) { Before = Before };

        await using var zip = await query.Execute(
            CreateExecutor(isAdministrator: true)
        );

        using var archive = new ZipArchive(zip, ZipArchiveMode.Read);
        var entry = Assert.Single(archive.Entries);
        Assert.Equal(ToolCallExportWriter.EntryName, entry.FullName);
        using var reader = new StreamReader(entry.Open());
        var lines = (await reader.ReadToEndAsync())
            .Split('\n', StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal(2, lines.Length);
        using var first = JsonDocument.Parse(lines[0]);
        Assert.Equal(AggregateId, first.RootElement.GetProperty("aggregateId").GetGuid());
        Assert.Equal(1u, first.RootElement.GetProperty("orderNumber").GetUInt32());
        Assert.Equal(
            "2026-10-01T10:00:00Z",
            first.RootElement.GetProperty("timestamp").GetString()
        );
        Assert.Equal(
            "ClaudeToolCallRecordedV1",
            first.RootElement.GetProperty("eventName").GetString()
        );
        Assert.Equal(
            "memory-state-machine",
            first.RootElement.GetProperty("stateMachineId").GetString()
        );
        Assert.Equal(
            "Bash",
            first.RootElement.GetProperty("data").GetProperty("toolName").GetString()
        );
        Assert.Equal(["ReadToolCallEvents 2026-10-31T23:00:00Z"], repository.Calls);
    }

    private static string WithCacheState(string call, IMemoryCache cache) =>
        $"{call} {(cache.TryGetValue("stateInfo:memory", out _) ? "cached" : "cleared")}";

    private static Executor CreateExecutor(bool isAdministrator) =>
        new()
        {
            Id = EventExecutor.FromDatabaseGuid(
                Guid.Parse("11111111-1111-1111-1111-111111111111")
            ),
            IsAdministrator = isAdministrator
        };

    private static ToolCallEventExportLine CreateLine(
        uint orderNumber,
        string eventName,
        string dataJson
    ) =>
        new(
            AggregateId,
            orderNumber,
            new DateTime(2026, 10, 1, 10, 0, 0, DateTimeKind.Utc),
            eventName,
            "memory-state-machine",
            Guid.Parse("11111111-1111-1111-1111-111111111111"),
            dataJson
        );

    private sealed class StubToolCallCleanupRepository(
        List<ToolCallEventExportLine> lines
    ) : IToolCallCleanupRepository
    {
        public List<string> Calls { get; } = [];
        public Func<string, string> OnCall { get; init; } = call => call;

        public async IAsyncEnumerable<ToolCallEventExportLine> ReadToolCallEvents(
            DateTime before,
            [EnumeratorCancellation] CancellationToken cancellationToken
        )
        {
            Calls.Add(OnCall($"ReadToolCallEvents {before:yyyy-MM-ddTHH:mm:ssZ}"));

            foreach (var line in lines)
            {
                await Task.Yield();
                yield return line;
            }
        }

        public Task<ToolCallCleanupCounts> Delete(
            DateTime before,
            CancellationToken cancellationToken
        )
        {
            Calls.Add(OnCall($"Delete {before:yyyy-MM-ddTHH:mm:ssZ}"));

            return Task.FromResult(new ToolCallCleanupCounts(3, 2, 7));
        }

        public Task<long> Compact(CancellationToken cancellationToken)
        {
            Calls.Add(OnCall("Compact"));

            return Task.FromResult(4096L);
        }
    }
}
