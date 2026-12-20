using AdministrationModule.Application.DTOs.ToolCalls;

namespace AdministrationModule.Application.Persistence.ToolCalls;

public interface IToolCallCleanupRepository
{
    /// <summary>Streams the tool call events with a timestamp before <paramref name="before"/>, oldest first.</summary>
    IAsyncEnumerable<ToolCallEventExportLine> ReadToolCallEvents(
        DateTime before,
        CancellationToken cancellationToken
    );

    /// <summary>
    /// Deletes, in one transaction, the tool call events and tool call read model rows
    /// before <paramref name="before"/> and every sent outbox row.
    /// </summary>
    Task<ToolCallCleanupCounts> Delete(
        DateTime before,
        CancellationToken cancellationToken
    );

    /// <summary>Rewrites the cleaned tables so the freed space goes back to the disk; returns the bytes freed.</summary>
    Task<long> Compact(CancellationToken cancellationToken);
}
