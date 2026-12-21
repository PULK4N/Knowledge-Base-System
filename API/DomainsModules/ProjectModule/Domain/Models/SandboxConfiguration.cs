using IdentityModule.Shared;
using ProjectModule.Shared;

namespace ProjectModule.Domain.Models;

public sealed record SandboxConfiguration(UserId CoordinatorAgentId)
{
    public UserId CoordinatorAgentId { get; set; } = CoordinatorAgentId;
    public bool AutoCreateSandboxes { get; set; }
    public Dictionary<SandboxId, Sandbox> Sandboxes { get; } = [];
}
