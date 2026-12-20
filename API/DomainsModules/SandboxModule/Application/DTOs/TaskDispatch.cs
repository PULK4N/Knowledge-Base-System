namespace SandboxModule.Application.DTOs;

public sealed record TaskDispatch(Guid AgentId, Guid? ThreadId, Guid? TaskId, int? Attempt, Guid ExecutionId, Guid? ResultId);
