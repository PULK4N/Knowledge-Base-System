namespace ProjectModule.Shared;

/// <summary>Every sandbox agent has one Artemis queue its supervisor reads, through the KB API.</summary>
public static class AgentQueue
{
    public const string Prefix = "knowledge-base.sandbox.agent.";

    public static string ForSandbox(Guid sandboxId) => "knowledge-base.sandbox.runtime." + sandboxId.ToString("D");

    public static string NameFor(Guid agentId) => Prefix + agentId.ToString("D");
}
