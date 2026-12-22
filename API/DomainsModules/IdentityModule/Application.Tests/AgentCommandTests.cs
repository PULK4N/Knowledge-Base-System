using ActionModule.Shared.Models;
using EventSourcing.Shared.Exceptions;
using EventSourcing.Shared.Models;
using IdentityModule.Application.Commands;
using IdentityModule.Application.Queries;
using IdentityModule.Domain.Events;
using IdentityModule.Shared;

namespace IdentityModule.Application.Tests;

public sealed class AgentCommandTests
{
    private static readonly AggregateId AgentId =
        AggregateId.FromDatabaseGuid(Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb"));

    [Theory]
    [InlineData(" Codex agent ", "Codex agent")]
    [InlineData(null, "codex")]
    [InlineData(" ", "codex")]
    public async Task CreateAgent_WritesAgentCreatedAndReturnsTheAgent(string? displayName, string expectedDisplayName)
    {
        var context = new IdentityTestContext();

        var agent = await new CreateAgentCommand(context.Handler)
        {
            UserName = " codex ",
            DisplayName = displayName,
            Permissions = ["memory.write", "skills.read", "memory.write"]
        }.Execute(IdentityTestContext.Executor);

        var payload = Assert.Single(context.Written);
        var created = Assert.IsType<AgentCreatedV1>(payload.EventData);
        Assert.Equal("codex", created.UserName);
        Assert.Equal(expectedDisplayName, created.DisplayName);
        Assert.False(created.IsAdministrator);
        Assert.Equal(["memory.write", "skills.read"], created.Permissions.ToList());
        Assert.Equal(payload.EventExecutionInfo.AggregateId.Value, agent.Id);
        Assert.Equal(("codex", expectedDisplayName, false), (agent.UserName, agent.DisplayName, agent.IsAdministrator));
        Assert.Equal(["memory.write", "skills.read"], agent.Permissions);
    }

    [Fact]
    public async Task CreateAgent_WithUnknownPermission_IsRejectedAndWritesNothing()
    {
        var context = new IdentityTestContext();

        await Assert.ThrowsAsync<EventValidationException>(() => new CreateAgentCommand(context.Handler)
        {
            UserName = "codex",
            Permissions = ["everything"]
        }.Execute(IdentityTestContext.Executor));

        Assert.Empty(context.Written);
    }

    [Fact]
    public async Task SetAgentPermissions_WritesNewPermissionsAndReturnsTheAgent()
    {
        var context = new IdentityTestContext()
            .With(AgentId, new AgentCreatedV1("codex", "Codex", false, ["memory.write"]));

        var agent = await new SetAgentPermissionsCommand(context.Handler)
        {
            AgentId = AgentId.Value,
            IsAdministrator = true,
            Permissions = ["features.write"]
        }.Execute(IdentityTestContext.Executor);

        var permissionsSet = Assert.IsType<AgentPermissionsSetV1>(Assert.Single(context.Written).EventData);
        Assert.True(permissionsSet.IsAdministrator);
        Assert.Equal(["features.write"], permissionsSet.Permissions.ToList());
        Assert.Equal(AgentId.Value, agent.Id);
        Assert.True(agent.IsAdministrator);
        Assert.Equal(["features.write"], agent.Permissions);
    }

    [Theory]
    [InlineData(" codex-cli ", " Codex CLI ", "codex-cli", "Codex CLI")]
    [InlineData("codex-cli", null, "codex-cli", "codex-cli")]
    [InlineData("codex", "Codex", null, null)]
    public async Task UpdateAgent_SetsPermissionsAndRenamesOnlyWhenANameChanged(
        string userName, string? displayName, string? renamedUserName, string? renamedDisplayName)
    {
        var context = new IdentityTestContext()
            .With(AgentId, new AgentCreatedV1("codex", "Codex", false, ["memory.write"]));

        var agent = await new UpdateAgentCommand(context.Handler)
        {
            AgentId = AgentId.Value,
            UserName = userName,
            DisplayName = displayName,
            Permissions = ["features.write"]
        }.Execute(IdentityTestContext.Executor);

        var permissionsSet = Assert.IsType<AgentPermissionsSetV1>(context.Written[0].EventData);
        Assert.Equal(["features.write"], permissionsSet.Permissions.ToList());
        Assert.Equal(["features.write"], agent.Permissions);
        if (renamedUserName is null)
        {
            Assert.Single(context.Written);
            Assert.Equal(("codex", "Codex"), (agent.UserName, agent.DisplayName));
            return;
        }

        var renamed = Assert.IsType<AgentRenamedV1>(context.Written[1].EventData);
        Assert.Equal((renamedUserName, renamedDisplayName), (renamed.UserName, renamed.DisplayName));
        Assert.Equal((renamedUserName, renamedDisplayName), (agent.UserName, agent.DisplayName));
    }

    [Theory]
    [InlineData(null, null, null, null)]
    [InlineData(" ", "", null, null)]
    [InlineData(" gpt-6.1-sol ", " high ", "gpt-6.1-sol", "high")]
    [InlineData(null, "low", "", "low")]
    public async Task CreateAgent_AddsTheModelEventOnlyWhenAModelOrReasoningIsGiven(
        string? model, string? reasoning, string? savedModel, string? savedReasoning)
    {
        var context = new IdentityTestContext();

        var agent = await new CreateAgentCommand(context.Handler)
        {
            UserName = "codex",
            Model = model,
            Reasoning = reasoning
        }.Execute(IdentityTestContext.Executor);

        Assert.IsType<AgentCreatedV1>(context.Written[0].EventData);
        if (savedModel is null)
        {
            Assert.Single(context.Written);
            Assert.Equal(("", ""), (agent.Model, agent.Reasoning));
            return;
        }

        var modelSet = Assert.IsType<AgentModelSetV1>(context.Written[1].EventData);
        Assert.Equal(context.Written[0].EventExecutionInfo.AggregateId, context.Written[1].EventExecutionInfo.AggregateId);
        Assert.Equal((savedModel, savedReasoning), (modelSet.Model, modelSet.Reasoning));
        Assert.Equal((savedModel, savedReasoning), (agent.Model, agent.Reasoning));
    }

    [Theory]
    [InlineData("gpt-6.1-sol", "high", false)]
    [InlineData(" gpt-6.1-sol ", " high ", false)]
    [InlineData("gpt-6.1-luna", "high", true)]
    [InlineData("gpt-6.1-sol", null, true)]
    [InlineData(null, null, true)]
    public async Task UpdateAgent_SetsTheModelOnlyWhenItChanged(string? model, string? reasoning, bool changed)
    {
        var context = new IdentityTestContext()
            .With(AgentId, new AgentCreatedV1("codex", "Codex", false, []))
            .With(AgentId, new AgentModelSetV1("gpt-6.1-sol", "high"));

        var agent = await new UpdateAgentCommand(context.Handler)
        {
            AgentId = AgentId.Value,
            UserName = "codex",
            DisplayName = "Codex",
            Model = model,
            Reasoning = reasoning
        }.Execute(IdentityTestContext.Executor);

        var expected = (model?.Trim() ?? "", reasoning?.Trim() ?? "");
        Assert.IsType<AgentPermissionsSetV1>(context.Written[0].EventData);
        Assert.Equal(changed ? 2 : 1, context.Written.Count);
        if (changed)
        {
            var modelSet = Assert.IsType<AgentModelSetV1>(context.Written[1].EventData);
            Assert.Equal(expected, (modelSet.Model, modelSet.Reasoning));
        }
        Assert.Equal(expected, (agent.Model, agent.Reasoning));
    }

    [Fact]
    public async Task SetAgentPermissions_OnTheAdministratorAccount_IsRejectedAndWritesNothing()
    {
        var context = new IdentityTestContext().WithAdministrator();

        await Assert.ThrowsAsync<EventValidationException>(() => new SetAgentPermissionsCommand(context.Handler)
        {
            AgentId = IdentityDefaults.AdministratorId.Value,
            Permissions = ["features.write"]
        }.Execute(IdentityTestContext.Executor));

        Assert.Empty(context.Written);
    }

    [Fact]
    public async Task AgentActions_ByANonAdministrator_AreRejectedAndWriteNothing()
    {
        var context = new IdentityTestContext()
            .With(AgentId, new AgentCreatedV1("codex", "Codex", false, ["memory.write"]));
        var agent = new Executor
        {
            Id = EventExecutor.FromDatabaseGuid(AgentId.Value),
            Permissions = Permissions.All.ToHashSet()
        };

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            new CreateAgentCommand(context.Handler) { UserName = "other" }.Execute(agent));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            new SetAgentPermissionsCommand(context.Handler) { AgentId = AgentId.Value, IsAdministrator = true }
                .Execute(agent));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            new UpdateAgentCommand(context.Handler) { AgentId = AgentId.Value, UserName = "renamed" }
                .Execute(agent));
        // IsAuthorized only looks at the executor, so the query needs no repository here.
        Assert.False(await new ListAgentsQuery(null!).IsAuthorized(agent));
        Assert.Empty(context.Written);
    }
}
