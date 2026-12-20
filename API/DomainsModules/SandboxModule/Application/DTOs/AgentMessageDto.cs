namespace SandboxModule.Application.DTOs;

/// <summary>A message from the agent's queue; acknowledge it with <see cref="DeliveryId"/> once handled.</summary>
public sealed record AgentMessageDto(
    Guid DeliveryId,
    Guid? AgentId,
    Guid? MessageId,
    string Kind,
    Guid? ThreadId,
    string? Text,
    Guid? TaskId,
    int? Attempt,
    Guid? ResultId,
    Guid? RequestId
);
