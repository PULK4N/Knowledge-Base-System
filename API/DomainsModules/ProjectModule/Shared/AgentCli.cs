using System.Text.Json.Serialization;

namespace ProjectModule.Shared;

/// <summary>The agent program a sandbox container runs.</summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum AgentCli
{
    Codex
}
