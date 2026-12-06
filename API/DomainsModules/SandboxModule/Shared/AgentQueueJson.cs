using System.Text.Json;

namespace SandboxModule.Shared;

public static class AgentQueueJson
{
    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);
}
