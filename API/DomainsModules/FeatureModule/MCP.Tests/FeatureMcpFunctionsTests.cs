using ActionModule.Shared;
using ActionModule.Shared.Models;
using FeatureModule.Application.Commands;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using System.Text.Json;
using ModelContextProtocol.Server;

namespace FeatureModule.MCP.Tests;

public sealed class FeatureMcpFunctionsTests
{
    private static readonly List<string> ExpectedFunctionNames =
    [
        "feature_list",
        "feature_get_by_name",
        "feature_get",
        "feature_plan_get",
        "feature_record_search",
        "feature_record_get",
        "feature_record_list",
        "feature_review_note_list",
        "feature_reviewer_list",
        "feature_add",
        "feature_remove",
        "feature_status_update",
        "feature_summary_update",
        "feature_record_add",
        "feature_record_update",
        "feature_record_remove",
        "feature_review_note_add",
        "feature_review_note_update",
        "feature_review_note_remove",
        "feature_reviewer_add",
        "feature_reviewer_update",
        "feature_reviewer_remove",
        "feature_plan_add",
        "feature_plan_update",
        "feature_plan_status_update",
        "feature_plan_previous_set",
        "feature_branch_set",
        "feature_composite_branch_set",
        "feature_plan_branch_add",
        "feature_plan_branch_sources_set",
        "feature_plan_branch_update",
        "feature_plan_branch_remove",
        "feature_plan_remove",
        "feature_requirement_list",
        "feature_requirement_get",
        "feature_dod_list",
        "feature_dod_get",
        "feature_script_list",
        "feature_script_get",
        "feature_requirement_add",
        "feature_requirement_update",
        "feature_requirement_remove",
        "feature_dod_add",
        "feature_dod_update",
        "feature_dod_remove",
        "feature_dod_state_set",
        "feature_dod_move",
        "feature_script_add",
        "feature_script_update",
        "feature_script_remove",
        "feature_script_snapshot_set",
        "feature_script_snapshot_get",
        "feature_plan_review_note_list",
        "feature_plan_review_note_add",
        "feature_plan_review_note_update",
        "feature_plan_review_note_remove",
        "feature_plan_reviewer_list",
        "feature_plan_reviewer_add",
        "feature_plan_reviewer_update",
        "feature_plan_reviewer_remove"
    ];

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Mutation_binds_injected_context_even_when_hidden_from_schema(bool supplyMemoryId)
    {
        var command = new UpdateFeatureStatusCommand(null!)
        {
            FeatureId = Guid.Empty,
            Status = string.Empty
        };
        using var services = new ServiceCollection()
            .AddSingleton(command)
            .AddSingleton<IExecutorProvider>(new UnavailableExecutorProvider())
            .BuildServiceProvider();
        var featureId = Guid.NewGuid();
        var sessionId = Guid.NewGuid();
        var memoryId = Guid.NewGuid();
        var arguments = new AIFunctionArguments
        {
            Services = services,
            ["featureId"] = JsonSerializer.SerializeToElement(featureId),
            ["status"] = "Implementing",
            ["compositeBranchName"] = "feature/testing",
            ["sessionId"] = JsonSerializer.SerializeToElement(sessionId)
        };
        if (supplyMemoryId)
            arguments["memoryAggregateId"] = JsonSerializer.SerializeToElement(memoryId);
        var function = FeatureMcpFunctions.Create().Single(
            function => function.Name == "feature_status_update"
        );

        await Assert.ThrowsAsync<ExecutorUnavailableException>(
            () => function.InvokeAsync(arguments).AsTask()
        );

        Assert.Equal(featureId, command.FeatureId);
        Assert.Equal("Implementing", command.Status);
        Assert.Equal("feature/testing", command.CompositeBranchName);
        Assert.Equal(sessionId, command.SessionId);
        Assert.Equal(supplyMemoryId ? memoryId : Guid.Empty, command.MemoryAggregateId);
    }

    private sealed class ExecutorUnavailableException : Exception;

    private sealed class UnavailableExecutorProvider : IExecutorProvider
    {
        public Task<Executor> GetExecutor() => throw new ExecutorUnavailableException();
    }

    [Fact]
    public void Create_ExposesEveryFeatureActionAsMcpTool()
    {
        var functions = FeatureMcpFunctions.Create();

        Assert.Equal(
            ExpectedFunctionNames,
            functions.Select(function => function.Name)
        );

        foreach (var function in functions)
        {
            var properties = function.JsonSchema.GetProperty(
                "properties"
            );
            Assert.False(properties.TryGetProperty("services", out _));
            Assert.False(properties.TryGetProperty("sessionId", out _));
            Assert.False(properties.TryGetProperty("memoryAggregateId", out _));

            var tool = McpServerTool.Create(function);
            Assert.Equal(function.Name, tool.ProtocolTool.Name);
            Assert.Equal(
                function.JsonSchema,
                tool.ProtocolTool.InputSchema
            );
        }
    }

    [Fact]
    public void List_requires_no_arguments_and_get_by_name_requires_name()
    {
        var functions = FeatureMcpFunctions.Create();
        var listProperties = functions
            .Single(function => function.Name == "feature_list")
            .JsonSchema
            .GetProperty("properties");
        var getByName = functions.Single(
            function => function.Name == "feature_get_by_name"
        );

        Assert.Empty(listProperties.EnumerateObject());
        Assert.Equal(
            ["name"],
            getByName.JsonSchema
                .GetProperty("required")
                .EnumerateArray()
                .Select(element => element.GetString())
                .ToList()
        );
    }

    [Theory]
    [InlineData("feature_plan_add")]
    [InlineData("feature_plan_update")]
    public void PlanWrite_ExposesOptionalContentTypeAndPlanDetails(
        string functionName
    )
    {
        var function = FeatureMcpFunctions.Create().Single(
            item => item.Name == functionName
        );
        var schema = function.JsonSchema;
        var contentType = schema
            .GetProperty("properties")
            .GetProperty("contentType");
        var required = schema
            .GetProperty("required")
            .EnumerateArray()
            .Select(element => element.GetString())
            .ToList();

        Assert.Equal("Markdown", contentType.GetProperty("default").GetString());
        Assert.Equal(
            ["Markdown", "Html"],
            contentType
                .GetProperty("enum")
                .EnumerateArray()
                .Select(element => element.GetString())
        );
        Assert.DoesNotContain("contentType", required);
        Assert.Equal(
            "NotStarted",
            schema.GetProperty("properties").GetProperty("status")
                .GetProperty("default").GetString()
        );
        Assert.False(
            schema.GetProperty("properties").TryGetProperty("branch", out _)
        );
        Assert.DoesNotContain("additionalInfo", required);
        Assert.DoesNotContain("status", required);
        Assert.Equal(functionName == "feature_plan_add", required.Contains("branchName"));
    }

    [Theory]
    [InlineData("feature_record_add")]
    [InlineData("feature_record_update")]
    public void RecordWrite_RequiresTypeTitleAndContentWithOptionalSource(
        string functionName
    )
    {
        var schema = FeatureMcpFunctions.Create()
            .Single(item => item.Name == functionName)
            .JsonSchema;
        var properties = schema.GetProperty("properties");
        var required = schema
            .GetProperty("required")
            .EnumerateArray()
            .Select(element => element.GetString())
            .ToList();

        Assert.Equal(
            ["Other", "Code", "Web", "Mcp"],
            properties.GetProperty("sourceType")
                .GetProperty("enum")
                .EnumerateArray()
                .Where(element => element.ValueKind == JsonValueKind.String)
                .Select(element => element.GetString())
        );
        Assert.Equal(
            functionName == "feature_record_add",
            properties.TryGetProperty("planIds", out _)
        );
        Assert.Contains("featureId", required);
        Assert.Contains("type", required);
        Assert.Contains("title", required);
        Assert.Contains("content", required);
        Assert.DoesNotContain("sourceType", required);
        Assert.DoesNotContain("sourceReference", required);
        Assert.DoesNotContain("planIds", required);
    }

    [Theory]
    [InlineData("feature_plan_add")]
    [InlineData("feature_plan_update")]
    public void PlanWrite_ExposesOptionalRecordIds(string functionName)
    {
        var schema = FeatureMcpFunctions.Create()
            .Single(item => item.Name == functionName)
            .JsonSchema;
        var required = schema
            .GetProperty("required")
            .EnumerateArray()
            .Select(element => element.GetString())
            .ToList();

        Assert.True(
            schema.GetProperty("properties").TryGetProperty("recordIds", out _)
        );
        Assert.DoesNotContain("recordIds", required);
    }

    [Theory]
    [InlineData("feature_plan_add", "branchSources", false)]
    [InlineData("feature_plan_branch_add", "sources", false)]
    [InlineData("feature_plan_branch_sources_set", "sources", true)]
    public void Branch_sources_are_objects_with_an_optional_plan_id(
        string functionName,
        string parameterName,
        bool required
    )
    {
        var schema = FeatureMcpFunctions.Create()
            .Single(item => item.Name == functionName)
            .JsonSchema;
        var items = schema.GetProperty("properties")
            .GetProperty(parameterName)
            .GetProperty("items");
        var requiredNames = schema
            .GetProperty("required")
            .EnumerateArray()
            .Select(element => element.GetString())
            .ToList();

        Assert.True(items.GetProperty("properties").TryGetProperty("planId", out _));
        Assert.True(items.GetProperty("properties").TryGetProperty("branchName", out _));
        Assert.Equal(required, requiredNames.Contains(parameterName));
    }

    [Theory]
    [InlineData("feature_plan_status_update")]
    [InlineData("feature_plan_update")]
    public void Completing_tools_take_optional_merge_targets(string functionName)
    {
        var schema = FeatureMcpFunctions.Create()
            .Single(item => item.Name == functionName)
            .JsonSchema;
        var properties = schema.GetProperty("properties")
            .GetProperty("mergedInto")
            .GetProperty("items")
            .GetProperty("properties");

        Assert.True(properties.TryGetProperty("branchName", out _));
        Assert.True(properties.TryGetProperty("intoPlanId", out _));
        Assert.True(properties.TryGetProperty("intoBranchName", out _));
        Assert.DoesNotContain(
            "mergedInto",
            schema.GetProperty("required").EnumerateArray().Select(element => element.GetString())
        );
    }

    [Theory]
    [InlineData("feature_add")]
    [InlineData("feature_status_update")]
    [InlineData("feature_summary_update")]
    public void Feature_writes_accept_an_optional_composite_testing_branch(string functionName)
    {
        var schema = FeatureMcpFunctions.Create().Single(item => item.Name == functionName).JsonSchema;
        Assert.True(schema.GetProperty("properties").TryGetProperty("compositeBranchName", out _));
        Assert.DoesNotContain("compositeBranchName", schema.GetProperty("required").EnumerateArray().Select(item => item.GetString()));
    }

    [Fact]
    public void Get_RequiresFeatureIdButNotOrderNumber()
    {
        var function = FeatureMcpFunctions.Create().Single(
            item => item.Name == "feature_get"
        );
        var required = function.JsonSchema
            .GetProperty("required")
            .EnumerateArray()
            .Select(element => element.GetString())
            .ToList();

        Assert.Contains("featureId", required);
        Assert.DoesNotContain("orderNumber", required);
    }

    [Fact]
    public void PlanGet_RequiresFeatureAndPlanIdsButNotOrderNumber()
    {
        var required = FeatureMcpFunctions.Create()
            .Single(item => item.Name == "feature_plan_get")
            .JsonSchema.GetProperty("required")
            .EnumerateArray()
            .Select(element => element.GetString())
            .ToList();

        Assert.Contains("featureId", required);
        Assert.Contains("planId", required);
        Assert.DoesNotContain("orderNumber", required);
    }

    [Fact]
    public void RecordGet_RequiresFeatureAndRecordIds()
    {
        var required = FeatureMcpFunctions.Create()
            .Single(item => item.Name == "feature_record_get")
            .JsonSchema.GetProperty("required")
            .EnumerateArray()
            .Select(element => element.GetString())
            .ToList();

        Assert.Contains("featureId", required);
        Assert.Contains("recordIds", required);
        Assert.DoesNotContain("orderNumber", required);
    }

    [Fact]
    public void ReviewNoteList_RequiresFeatureIdButNotOrderNumber()
    {
        var required = FeatureMcpFunctions.Create()
            .Single(item => item.Name == "feature_review_note_list")
            .JsonSchema.GetProperty("required")
            .EnumerateArray()
            .Select(element => element.GetString())
            .ToList();

        Assert.Contains("featureId", required);
        Assert.DoesNotContain("orderNumber", required);
    }

    [Fact]
    public void RecordList_RequiresFeatureIdButNotOrderNumber()
    {
        var required = FeatureMcpFunctions.Create()
            .Single(item => item.Name == "feature_record_list")
            .JsonSchema.GetProperty("required")
            .EnumerateArray()
            .Select(element => element.GetString())
            .ToList();

        Assert.Contains("featureId", required);
        Assert.DoesNotContain("orderNumber", required);
    }
    [Theory]
    [InlineData("feature_reviewer_add", false)]
    [InlineData("feature_reviewer_update", true)]
    public void Reviewer_mutations_require_content_and_review_level_without_a_skill(string name, bool requiresId)
    {
        var schema = FeatureMcpFunctions.Create().Single(function => function.Name == name).JsonSchema;
        var required = schema.GetProperty("required").EnumerateArray().Select(item => item.GetString()).ToList();
        Assert.Contains("title", required);
        Assert.Contains("description", required);
        Assert.Contains("reviewLevel", required);
        Assert.Equal(requiresId, required.Contains("reviewerId"));
        Assert.False(schema.GetProperty("properties").TryGetProperty("skillId", out _));
    }

}
