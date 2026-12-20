using System.Text.Json;
using Microsoft.Extensions.AI;
using ModelContextProtocol.Server;
using SandboxModule.Application.DTOs;

namespace SandboxModule.MCP.Tests;

public sealed class SandboxMcpFunctionsTests
{
    [Theory]
    [InlineData("agent_spawn", new[] { "tasks" }, new[] { "tasks" })]
    [InlineData("agent_send", new[] { "taskId", "message" }, new[] { "taskId", "message" })]
    [InlineData("task_note_add", new[] { "content" }, new[] { "content" })]
    [InlineData("task_notes_read", new[] { "taskId", "includeDescendants" }, new[] { "taskId" })]
    [InlineData("host_action_list", new string[0], new string[0])]
    [InlineData("host_action_get", new[] { "action" }, new[] { "action" })]
    [InlineData("host_action_request", new[] { "action", "args" }, new[] { "action" })]
    public void EachToolAsksOnlyForWhatTheAgentChooses(string name, string[] parameters, string[] requiredParameters)
    {
        var function = Assert.Single(SandboxMcpFunctions.Create(), tool => tool.Name == name);
        var properties = function.JsonSchema.GetProperty("properties");
        var required = function.JsonSchema.TryGetProperty("required", out var values)
            ? values.EnumerateArray().Select(value => value.GetString()).ToList()
            : [];

        Assert.Equal(parameters, properties.EnumerateObject().Select(property => property.Name));
        Assert.Equal(requiredParameters, required);
        Assert.Equal(function.JsonSchema, McpServerTool.Create(function).ProtocolTool.InputSchema);
    }

    [Fact]
    public void TheResultTellsThePluginHookWhetherToInterrupt()
    {
        var result = new HostActionRequestResult(
            true, Guid.Parse("01938b2e-0000-7000-8000-000000000000"), "build queued", true);

        var json = JsonSerializer.SerializeToElement(result, AIJsonUtilities.DefaultOptions);

        Assert.True(json.GetProperty("interrupt").GetBoolean());
        Assert.Equal("build queued", json.GetProperty("message").GetString());
    }
}
