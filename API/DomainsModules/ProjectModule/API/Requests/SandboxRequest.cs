using ProjectModule.Shared;

namespace ProjectModule.API.Requests;

public sealed record SandboxRequest(Guid AgentId, AgentCli AgentCli, string RepositoryPath);
