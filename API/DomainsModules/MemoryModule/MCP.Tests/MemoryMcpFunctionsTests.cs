using MemoryModule.Application.DTOs;
using ModelContextProtocol.Server;

namespace MemoryModule.MCP.Tests;

public sealed class MemoryMcpFunctionsTests
{
    [Fact]
    public void Create_exposes_every_memory_action_as_an_mcp_compatible_function()
    {
        var functions = MemoryMcpFunctions.Create();

        Assert.Equal(
            new List<string>
            {
                "memory_search",
                "memory_search_by_time",
                "memory_models_list",
                "memory_conversation_get",
                "memory_prompt_window_get",
                "memory_tool_call_search",
                "memory_summary_add"
            },
            functions.Select(function => function.Name)
        );

        foreach (var function in functions)
        {
            var properties = function.JsonSchema.GetProperty("properties");

            Assert.False(properties.TryGetProperty("services", out _));

            var tool = McpServerTool.Create(function);

            Assert.Equal(function.Name, tool.ProtocolTool.Name);
            Assert.Equal(function.JsonSchema, tool.ProtocolTool.InputSchema);
        }
    }

    [Fact]
    public void Tool_call_search_exposes_only_optional_filters()
    {
        var function = MemoryMcpFunctions.Create().Single(
            function => function.Name == "memory_tool_call_search"
        );
        var properties = function.JsonSchema.GetProperty("properties");

        Assert.False(function.JsonSchema.TryGetProperty("required", out var required)
            && required.GetArrayLength() > 0);
        foreach (
            var name in new List<string>
            {
                "inputKeywords",
                "outputKeywords",
                "memoryId",
                "threadId",
                "promptId",
                "toolName",
                "page",
                "pageSize",
                "payloadLength"
            }
        )
            Assert.True(properties.TryGetProperty(name, out _), name);
        Assert.Equal(
            4000,
            properties.GetProperty("payloadLength")
                .GetProperty("default")
                .GetInt32()
        );
    }

    [Theory]
    [InlineData(5, "{\"a\":", true)]
    [InlineData(100, "{\"a\":1}", false)]
    public void Tool_call_search_item_cuts_the_payload_to_the_limit(
        int payloadLength,
        string expectedPayload,
        bool expectedTruncated
    )
    {
        var item = MemoryToolCallSearchMcpItem.FromDto(
            new MemoryToolCallSearchItemDto(
                Guid.NewGuid(),
                Guid.NewGuid(),
                Guid.NewGuid(),
                0,
                DateTime.UnixEpoch,
                "Bash",
                "tool-use-1",
                "List files",
                "{\"a\":1}"
            ),
            payloadLength
        );

        Assert.Equal(expectedPayload, item.PayloadJson);
        Assert.Equal(expectedTruncated, item.PayloadTruncated);
    }

    [Fact]
    public void Search_requires_query_and_exposes_optional_token_budget()
    {
        var function = MemoryMcpFunctions.Create().Single(
            function => function.Name == "memory_search"
        );
        var properties = function.JsonSchema.GetProperty("properties");
        var required = function.JsonSchema
            .GetProperty("required")
            .EnumerateArray()
            .Select(element => element.GetString())
            .ToList();

        Assert.True(properties.TryGetProperty("query", out _));
        Assert.True(
            properties.TryGetProperty("maxTokens", out var maxTokens)
        );
        Assert.Equal(2000, maxTokens.GetProperty("default").GetInt32());
        Assert.Contains("query", required);
        Assert.DoesNotContain("maxTokens", required);
        Assert.True(properties.TryGetProperty("from", out _));
        Assert.True(properties.TryGetProperty("to", out _));
        Assert.DoesNotContain("from", required);
        Assert.DoesNotContain("to", required);
    }

    [Theory]
    [InlineData("memory_search")]
    [InlineData("memory_search_by_time")]
    public void Search_tools_expose_an_optional_model_filter(
        string functionName
    )
    {
        var function = MemoryMcpFunctions.Create().Single(
            function => function.Name == functionName
        );
        var required = function.JsonSchema.TryGetProperty(
            "required",
            out var requiredElement
        )
            ? requiredElement.EnumerateArray()
                .Select(element => element.GetString())
                .ToList()
            : [];

        Assert.True(
            function.JsonSchema.GetProperty("properties")
                .TryGetProperty("model", out _)
        );
        Assert.DoesNotContain("model", required);
    }

    [Theory]
    [InlineData("memory_search_by_time", "pageSize", 10, new string[] { })]
    [InlineData("memory_conversation_get", "limit", 10, new[] { "memoryId" })]
    public void Read_tools_expose_a_default_of_ten_items(
        string functionName,
        string sizeParameter,
        int defaultSize,
        string[] expectedRequired
    )
    {
        var function = MemoryMcpFunctions.Create().Single(
            function => function.Name == functionName
        );
        var properties = function.JsonSchema.GetProperty("properties");
        var required = function.JsonSchema.TryGetProperty(
            "required",
            out var requiredElement
        )
            ? requiredElement.EnumerateArray()
                .Select(element => element.GetString())
                .ToList()
            : [];

        Assert.Equal(
            defaultSize,
            properties.GetProperty(sizeParameter)
                .GetProperty("default")
                .GetInt32()
        );
        Assert.Equal(expectedRequired, required);
    }

    [Fact]
    public void Prompt_window_requires_only_the_memory_and_leaves_commentary_out_by_default()
    {
        var function = MemoryMcpFunctions.Create().Single(
            function => function.Name == "memory_prompt_window_get"
        );
        var properties = function.JsonSchema.GetProperty("properties");

        Assert.Equal(
            ["memoryId"],
            function.JsonSchema.GetProperty("required").EnumerateArray().Select(element => element.GetString())
        );
        Assert.False(properties.GetProperty("includeProgressComments").GetProperty("default").GetBoolean());
        Assert.Equal(1, properties.GetProperty("before").GetProperty("default").GetInt32());
        Assert.Equal(1, properties.GetProperty("after").GetProperty("default").GetInt32());
        Assert.Equal(2000, properties.GetProperty("maxTokens").GetProperty("default").GetInt32());
    }

    [Fact]
    public void Summary_exposes_optional_changed_entity_ids_and_excludes_usage()
    {
        var function = MemoryMcpFunctions.Create().Single(
            function => function.Name == "memory_summary_add"
        );
        var properties = function.JsonSchema.GetProperty("properties");
        var required = function.JsonSchema.GetProperty("required")
            .EnumerateArray().Select(element => element.GetString()).ToList();

        Assert.False(properties.TryGetProperty("threadId", out _));
        Assert.False(properties.TryGetProperty("sessionId", out _));
        Assert.Contains("summary", required);
        Assert.True(properties.TryGetProperty("relatedEntities", out var property));
        Assert.DoesNotContain("relatedEntities", required);
        Assert.Contains("created or updated", property.GetProperty("description").GetString());
        var entitySchema = property.GetProperty("items");
        var entityRequired = entitySchema.GetProperty("required")
            .EnumerateArray().Select(element => element.GetString()).ToList();
        Assert.Contains("type", entityRequired);
        Assert.Contains("id", entityRequired);
        var entityProperties = entitySchema.GetProperty("properties");
        Assert.True(entityProperties.TryGetProperty("id", out _));
        var types = entityProperties.GetProperty("type").GetProperty("enum")
            .EnumerateArray().Select(element => element.GetString()!).ToList();
        Assert.Equal(new List<string>
        {
            "Feature", "Skill", "FeaturePlan", "FeatureResearchDiscovery",
            "FeatureRecord", "FeatureReviewNote", "SkillAttachment", "Project", "Policy"
        }, types);
        Assert.Contains("Exclude entities only read, consulted, or used", function.Description);
    }
}
