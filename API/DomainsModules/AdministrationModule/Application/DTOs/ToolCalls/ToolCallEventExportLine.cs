namespace AdministrationModule.Application.DTOs.ToolCalls;

/// <summary>One event-store row of a tool call event; <see cref="DataJson"/> is the event JSON as stored.</summary>
public sealed record ToolCallEventExportLine(
    Guid AggregateId,
    uint OrderNumber,
    DateTime Timestamp,
    string EventName,
    string StateMachineId,
    Guid EventExecutor,
    string DataJson
);
