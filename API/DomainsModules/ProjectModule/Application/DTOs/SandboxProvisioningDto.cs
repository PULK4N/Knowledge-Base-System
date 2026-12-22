namespace ProjectModule.Application.DTOs;

public sealed record SandboxProvisioningDto(
    string SupervisorKey,
    Dictionary<Guid, string> AgentKeys,
    Dictionary<Guid, AgentModelDto> AgentModels);
