namespace SandboxModule.Application.DTOs;

public sealed record SandboxProvisioningDto(string SupervisorKey, Dictionary<Guid, string> AgentKeys);
