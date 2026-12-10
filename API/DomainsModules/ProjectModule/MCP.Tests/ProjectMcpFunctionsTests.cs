using Microsoft.Extensions.AI;
using ModelContextProtocol.Server;

namespace ProjectModule.MCP.Tests;

public sealed class ProjectMcpFunctionsTests
{
    private static readonly string[] ExpectedFunctionNames =
    [
        "policy_project_list",
        "policy_project_get_by_name",
        "policy_project_policy_list",
        "project_create",
        "policy_project_update",
        "policy_project_delete",
        "policy_project_repository_add",
        "policy_project_policy_add",
        "policy_project_policy_update",
        "policy_project_policy_remove",
        "policy_project_topic_add",
        "policy_project_topic_remove",
        "project_skill_add",
        "project_skill_update",
        "project_skill_remove",
        "project_review_level_models_set",
        "project_proposal_note_list",
        "project_proposal_note_add",
        "project_proposal_note_update",
        "project_proposal_note_remove",
        "project_sandbox_get",
        "project_sandbox_auto_create_set",
        "project_host_action_add",
        "project_host_action_update",
        "project_host_action_remove",
        "project_sandbox_add",
        "project_sandbox_update",
        "project_sandbox_remove"
    ];

    [Fact]
    public void Create_exposes_every_project_action_as_an_mcp_compatible_function()
    {
        var functions = ProjectMcpFunctions.Create();

        Assert.Equal(
            ExpectedFunctionNames,
            functions.Select(function => function.Name)
        );

        foreach (var function in functions)
        {
            var properties = function.JsonSchema
                .GetProperty("properties");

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
    [Theory]
    [InlineData("project_host_action_add", new[] { "projectId", "name", "description", "luaScript", "permissionId", "interrupt" })]
    [InlineData("project_host_action_update", new[] { "projectId", "actionId", "name", "description", "luaScript", "permissionId", "interrupt" })]
    [InlineData("project_sandbox_add", new[] { "projectId", "agentId", "repositoryPath" })]
    [InlineData("project_sandbox_auto_create_set", new[] { "projectId", "enabled" })]
    public void Sandbox_tools_require_only_the_fields_without_defaults(string name, string[] required)
    {
        var function = ProjectMcpFunctions.Create().Single(function => function.Name == name);

        Assert.Equal(
            required,
            function.JsonSchema.GetProperty("required").EnumerateArray().Select(element => element.GetString()));
    }

    [Fact]
    public void Project_list_requires_no_arguments_and_get_by_name_requires_name()
    {
        var functions = ProjectMcpFunctions.Create();
        var listProperties = functions
            .Single(function => function.Name == "policy_project_list")
            .JsonSchema
            .GetProperty("properties");
        var getByName = functions.Single(
            function => function.Name == "policy_project_get_by_name"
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


    [Fact]
    public void Repository_policies_are_not_reachable_over_mcp()
    {
        Assert.DoesNotContain(
            ProjectMcpFunctions.Create(),
            function => function.Name.Contains("by_repository", StringComparison.Ordinal)
        );
    }
}
