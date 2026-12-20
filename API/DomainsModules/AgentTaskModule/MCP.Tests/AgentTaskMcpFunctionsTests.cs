using ModelContextProtocol.Server;

namespace AgentTaskModule.MCP.Tests;

public sealed class AgentTaskMcpFunctionsTests
{
    [Theory]
    [InlineData("agent_spawn", new[] { "tasks" }, new[] { "tasks" })]
    [InlineData("agent_send", new[] { "taskId", "message" }, new[] { "taskId", "message" })]
    [InlineData("task_note_add", new[] { "content" }, new[] { "content" })]
    [InlineData("task_notes_read", new[] { "taskId", "includeDescendants" }, new[] { "taskId", "includeDescendants" })]
    public void EachToolAsksOnlyForWhatTheAgentChooses(string name, string[] parameters, string[] requiredParameters)
    {
        var function = Assert.Single(AgentTaskMcpFunctions.Create(), tool => tool.Name == name);
        var properties = function.JsonSchema.GetProperty("properties");
        var required = function.JsonSchema.TryGetProperty("required", out var values)
            ? values.EnumerateArray().Select(value => value.GetString()).ToList()
            : [];

        Assert.Equal(parameters, properties.EnumerateObject().Select(property => property.Name));
        Assert.Equal(requiredParameters, required);
        Assert.Equal(function.JsonSchema, McpServerTool.Create(function).ProtocolTool.InputSchema);
    }
}
