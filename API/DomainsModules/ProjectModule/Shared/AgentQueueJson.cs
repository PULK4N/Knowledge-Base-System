using System.Text.Json;

namespace ProjectModule.Shared;

public static class AgentQueueJson
{
    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);
}
