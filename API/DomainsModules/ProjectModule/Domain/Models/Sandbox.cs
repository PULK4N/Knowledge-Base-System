using IdentityModule.Shared;
using ProjectModule.Shared;

namespace ProjectModule.Domain.Models;

/// <summary>One agent container: which agent account it runs as, which agent program, which repository.</summary>
public sealed class Sandbox
{
    public SandboxId Id { get; init; }

    /// <summary>Only populated when replaying pre-configuration events.</summary>
    public UserId AgentId { get; init; }

    public AgentCli AgentCli { get; set; }

    /// <summary>One of the project's repository paths, as the host sees it.</summary>
    public string RepositoryPath { get; set; } = string.Empty;
}
