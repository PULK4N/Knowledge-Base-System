using ModelContextProtocol.Server;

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
}
