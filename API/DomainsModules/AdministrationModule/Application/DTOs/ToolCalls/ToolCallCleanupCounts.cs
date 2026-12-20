namespace AdministrationModule.Application.DTOs.ToolCalls;

public sealed record ToolCallCleanupCounts(
    int DeletedEvents,
    int DeletedToolCallEntries,
    int DeletedOutboxRows
);
