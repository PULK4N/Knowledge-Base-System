namespace SandboxModule.API.Requests;

public sealed record RegisterSandboxAgentsRequest(List<Guid> AgentIds);
