namespace SandboxModule.Application.DTOs;

public sealed record TaskTurnReport(TaskDispatch Dispatch, Guid? TurnId, string? Answer, string? Failure, bool Pending);
