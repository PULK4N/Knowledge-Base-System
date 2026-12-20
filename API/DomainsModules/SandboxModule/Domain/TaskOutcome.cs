using SandboxModule.Shared;

namespace SandboxModule.Domain;

public sealed record TaskOutcome(int Attempt, string Prompt, Guid? TurnId, TaskPhase Phase, string Response, Guid ResultId);
