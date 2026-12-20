namespace AdministrationModule.Application.DTOs.ToolCalls;

public sealed record ToolCallCleanupResult(
    int DeletedEvents,
    int DeletedToolCallEntries,
    int DeletedOutboxRows,
    long FreedBytes
);
