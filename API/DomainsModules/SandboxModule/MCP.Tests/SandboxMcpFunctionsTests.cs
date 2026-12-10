using System.Text.Json;
using Microsoft.Extensions.AI;
using ModelContextProtocol.Server;
using SandboxModule.Application.DTOs;

namespace SandboxModule.MCP.Tests;

public sealed class SandboxMcpFunctionsTests
{
    [Fact]
    public void TheToolAsksOnlyForTheActionAndItsArguments()
    {
        var function = Assert.Single(SandboxMcpFunctions.Create());
        var properties = function.JsonSchema.GetProperty("properties");
        var required = function.JsonSchema.GetProperty("required").EnumerateArray().Select(value => value.GetString());

        Assert.Equal("host_action_request", function.Name);
        Assert.Equal(["action", "args"], properties.EnumerateObject().Select(property => property.Name));
        Assert.Equal(["action"], required);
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
