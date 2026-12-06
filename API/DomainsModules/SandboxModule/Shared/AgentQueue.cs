namespace SandboxModule.Shared;

/// <summary>Every sandbox agent has one Artemis queue its supervisor reads, through the KB API.</summary>
public static class AgentQueue
{
    public const string Prefix = "knowledge-base.sandbox.agent.";

    public static string NameFor(Guid agentId) => Prefix + agentId.ToString("D");
}
