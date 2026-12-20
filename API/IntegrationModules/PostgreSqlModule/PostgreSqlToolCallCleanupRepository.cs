using System.Runtime.CompilerServices;
using AdministrationModule.Application.DTOs.ToolCalls;
using AdministrationModule.Application.Persistence.ToolCalls;
using EventSourcing.Persistence;
using EventSourcing.Persistence.Models;
using MemoryModule.Domain.Events;
using Microsoft.EntityFrameworkCore;

namespace PostgreSqlModule;

/// <summary>
/// Lives here rather than in AdministrationModule because it deletes from
/// <see cref="MemoryToolCallEntry"/>, which only this module knows, and runs PostgreSQL's VACUUM FULL.
/// </summary>
internal sealed class PostgreSqlToolCallCleanupRepository(
    EventSourcingDbContext dbContext
) : IToolCallCleanupRepository
{
    private static readonly string[] ToolCallEventNames =
    [
        nameof(ClaudeToolCallRecordedV1),
        nameof(CodexToolCallRecordedV1)
    ];

    // VACUUM FULL rewrites whole tables, which takes longer than the default 30 second command timeout.
    private static readonly TimeSpan CompactTimeout = TimeSpan.FromMinutes(30);

    public async IAsyncEnumerable<ToolCallEventExportLine> ReadToolCallEvents(
        DateTime before,
        [EnumeratorCancellation] CancellationToken cancellationToken
    )
    {
        var rows = ToolCallEvents(before)
            .AsNoTracking()
            .OrderBy(row => row.Timestamp)
            .ThenBy(row => row.AggregateId)
            .ThenBy(row => row.OrderNumber)
            .Select(
                row => new ToolCallEventExportLine(
                    row.AggregateId,
                    row.OrderNumber,
                    row.Timestamp,
                    row.EventName,
                    row.StateMachineId,
                    row.EventExecutor,
                    row.SerializedJsonData
                )
            )
            .AsAsyncEnumerable()
            .WithCancellation(cancellationToken);

        await foreach (var row in rows)
            yield return row;
    }

    public async Task<ToolCallCleanupCounts> Delete(
        DateTime before,
        CancellationToken cancellationToken
    )
    {
        await using var transaction =
            await dbContext.Database.BeginTransactionAsync(cancellationToken);

        var deletedEvents = await ToolCallEvents(before)
            .ExecuteDeleteAsync(cancellationToken);
        var deletedToolCallEntries = await dbContext
            .Set<MemoryToolCallEntry>()
            .Where(entry => entry.Timestamp < before)
            .ExecuteDeleteAsync(cancellationToken);
        var deletedOutboxRows = await dbContext
            .Set<SerializedPayloadMessage>()
            .Where(message => message.Status == MessageStatus.Sent)
            .ExecuteDeleteAsync(cancellationToken);

        await transaction.CommitAsync(cancellationToken);

        return new ToolCallCleanupCounts(
            deletedEvents,
            deletedToolCallEntries,
            deletedOutboxRows
        );
    }

    public async Task<long> Compact(CancellationToken cancellationToken)
    {
        var tables = new[]
        {
            TableName<SerializedEventPayload>(),
            TableName<MemoryToolCallEntry>(),
            TableName<SerializedPayloadMessage>()
        };
        var previousTimeout = dbContext.Database.GetCommandTimeout();
        dbContext.Database.SetCommandTimeout(CompactTimeout);

        try
        {
            var sizeBefore = await TotalSize(tables, cancellationToken);

            // VACUUM cannot run inside a transaction, so each table gets its own statement.
            // Table names come from the EF model, never from the request.
            foreach (var table in tables)
            {
                var vacuum = "VACUUM FULL " + table;
                await dbContext.Database.ExecuteSqlRawAsync(
                    vacuum,
                    cancellationToken
                );
            }

            var sizeAfter = await TotalSize(tables, cancellationToken);

            return Math.Max(0, sizeBefore - sizeAfter);
        }
        finally
        {
            dbContext.Database.SetCommandTimeout(previousTimeout);
        }
    }

    private IQueryable<SerializedEventPayload> ToolCallEvents(DateTime before) =>
        dbContext
            .Set<SerializedEventPayload>()
            .Where(
                row => ToolCallEventNames.Contains(row.EventName)
                    && row.Timestamp < before
            );

    private async Task<long> TotalSize(
        IEnumerable<string> tables,
        CancellationToken cancellationToken
    )
    {
        var sizes = string.Join(
            " + ",
            tables.Select(table => $"pg_total_relation_size('{table}')")
        );

        var sql = "SELECT (" + sizes + ")::bigint AS \"Value\"";

        return await dbContext.Database
            .SqlQueryRaw<long>(sql)
            .SingleAsync(cancellationToken);
    }

    /// <summary>The schema-qualified, quoted table name, e.g. <c>"public"."SerializedEventPayload"</c>.</summary>
    private string TableName<TEntity>()
    {
        var entityType = dbContext.Model.FindEntityType(typeof(TEntity))!;
        var schema = entityType.GetSchema() ?? "public";

        return $"\"{schema}\".\"{entityType.GetTableName()}\"";
    }
}
