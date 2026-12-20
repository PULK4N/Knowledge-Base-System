namespace SandboxModule.API.Requests;

public sealed record AssignSandboxThreadRequest(Guid ThreadId, Guid AgentId);
