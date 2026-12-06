using ActionModule.Shared.Models;
using EventSourcing.Core;
using EventSourcing.Shared.Models;
using ProjectModule.Application.Commands;
using ProjectModule.Application.Models;
using ProjectModule.Application.Queries;
using ProjectModule.Shared;

namespace ProjectModule.Application.Tests;

public sealed partial class ProjectCommandTests
{
    private const string BuildLua = """
        function build(args, ctx)
          return { shell = "bash", script = "dotnet build " .. quote_bash(args.target) }
        end
        """;

    [Fact]
    public async Task SandboxConfiguration_IsSavedAndReadBack()
    {
        var eventStore = new CapturingEventStoreWithOutbox();
        var handler = CreateHandler(eventStore);
        var projectId = await CreateSandboxProject(handler, "Sandbox project", "/repo/one");
        var agentId = await CreateAgent(handler, "codex");
        var permission = await AddPermission(handler, projectId, "sandbox.build");

        await new SetSandboxAutoCreateCommand(handler) { ProjectId = projectId.Value, Enabled = true }
            .Execute(Administrator);
        var actionId = await AddAction(handler, projectId, "build", permission);
        await new UpdateHostActionCommand(handler)
        {
            ProjectId = projectId.Value, ActionId = actionId, Name = "build", PermissionId = permission,
            LuaScript = BuildLua, Weight = ActionWeight.Heavy, TimeoutMinutes = 2, TimeoutSeconds = 30,
            AutoCompact = true, ToolResponse = "{actionName} queued", ResultMessage = "{actionName} {status}"
        }.Execute(Administrator);
        var sandboxId = Assert.IsType<SandboxAddedCommandResult>(await new AddSandboxCommand(handler)
        {
            ProjectId = projectId.Value, AgentId = agentId.Value, AgentCli = AgentCli.Codex, RepositoryPath = " /repo/one "
        }.Execute(Administrator)).SandboxId;

        var configuration = await new GetProjectSandboxConfigurationQuery(CreateCalculator(), eventStore)
        {
            ProjectId = projectId.Value
        }.Execute(Administrator);

        Assert.NotNull(configuration);
        Assert.True(configuration.AutoCreateSandboxes);
        var action = Assert.Single(configuration.Actions);
        Assert.Equal((actionId, "build", ActionWeight.Heavy, 2, 30, true), (action.Id, action.Name, action.Weight,
            action.TimeoutMinutes, action.TimeoutSeconds, action.AutoCompact));
        Assert.Equal(permission, action.PermissionId);
        var sandbox = Assert.Single(configuration.Sandboxes);
        Assert.Equal((sandboxId, agentId.Value, "/repo/one"), (sandbox.Id, sandbox.AgentId, sandbox.RepositoryPath));
    }

    [Fact]
    public async Task HostActionWithoutTimeout_GetsTheDefaultAndRemoveDropsIt()
    {
        var eventStore = new CapturingEventStoreWithOutbox();
        var handler = CreateHandler(eventStore);
        var projectId = await CreateSandboxProject(handler, "Default timeout", "/repo/one");
        var permission = await AddPermission(handler, projectId, "sandbox.build");
        var actionId = await AddAction(handler, projectId, "build", permission);

        Assert.Equal(TimeSpan.FromMinutes(30), ProjectState(eventStore, projectId).HostActions[new(actionId)].Timeout);

        await new RemoveHostActionCommand(handler) { ProjectId = projectId.Value, ActionId = actionId }
            .Execute(Administrator);
        Assert.Empty(ProjectState(eventStore, projectId).HostActions);
    }

    [Theory]
    [InlineData("{\"type\": 12}", BuildLua, "not valid JSON Schema")]
    [InlineData("{\"type\":\"object\"}", "function build(args, ctx", "does not compile")]
    [InlineData("{\"type\":\"object\"}", "function other() end", "must define a function named build")]
    public async Task HostActionWithBrokenDefinition_IsRejectedAndWritesNothing(
        string schema,
        string lua,
        string expected
    )
    {
        var eventStore = new CapturingEventStoreWithOutbox();
        var handler = CreateHandler(eventStore);
        var projectId = await CreateSandboxProject(handler, "Broken action", "/repo/one");
        var permission = await AddPermission(handler, projectId, "sandbox.build");
        var writeCount = eventStore.WriteCount;

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => new AddHostActionCommand(handler)
        {
            ProjectId = projectId.Value, Name = "build", PermissionId = permission, ArgsSchema = schema, LuaScript = lua
        }.Execute(Administrator));

        Assert.Contains(expected, error.Message);
        Assert.Equal(writeCount, eventStore.WriteCount);
    }

    [Fact]
    public async Task SandboxForAnAccountThatIsNotAnAgent_IsRejected()
    {
        var eventStore = new CapturingEventStoreWithOutbox();
        var handler = CreateHandler(eventStore);
        var projectId = await CreateSandboxProject(handler, "No agent", "/repo/one");

        await Assert.ThrowsAsync<InvalidOperationException>(() => new AddSandboxCommand(handler)
        {
            ProjectId = projectId.Value, AgentId = Guid.NewGuid(), RepositoryPath = "/repo/one"
        }.Execute(Administrator));
    }

    [Fact]
    public async Task SandboxesAreUpdatedAndRemoved()
    {
        var eventStore = new CapturingEventStoreWithOutbox();
        var handler = CreateHandler(eventStore);
        var projectId = await CreateSandboxProject(handler, "Sandbox edits", "/repo/one", "/repo/two");
        var agentId = await CreateAgent(handler, "codex");
        var sandboxId = Assert.IsType<SandboxAddedCommandResult>(await new AddSandboxCommand(handler)
        {
            ProjectId = projectId.Value, AgentId = agentId.Value, RepositoryPath = "/repo/one"
        }.Execute(Administrator)).SandboxId;

        await new UpdateSandboxCommand(handler)
        {
            ProjectId = projectId.Value, SandboxId = sandboxId, AgentId = agentId.Value, RepositoryPath = "/repo/two"
        }.Execute(Administrator);
        Assert.Equal("/repo/two", ProjectState(eventStore, projectId).Sandboxes[new(sandboxId)].RepositoryPath);

        await new RemoveSandboxCommand(handler) { ProjectId = projectId.Value, SandboxId = sandboxId }
            .Execute(Administrator);
        Assert.Empty(ProjectState(eventStore, projectId).Sandboxes);
    }

    [Fact]
    public async Task SandboxConfigurationCommandsAndQuery_AreForTheAdministratorOnly()
    {
        var agent = new Executor
        {
            Id = EventExecutor.FromDatabaseGuid(Guid.NewGuid()),
            Permissions = [new Permission("projects.write")]
        };

        Assert.False(await new SetSandboxAutoCreateCommand(null!) { ProjectId = Guid.NewGuid() }.IsAuthorized(agent));
        Assert.False(await new AddHostActionCommand(null!) { ProjectId = Guid.NewGuid() }.IsAuthorized(agent));
        Assert.False(await new AddSandboxCommand(null!) { ProjectId = Guid.NewGuid() }.IsAuthorized(agent));
        Assert.False(await new GetProjectSandboxConfigurationQuery(null!, null!) { ProjectId = Guid.NewGuid() }
            .IsAuthorized(agent));
        Assert.True(await new AddHostActionCommand(null!) { ProjectId = Guid.NewGuid() }.IsAuthorized(Administrator));
    }

    private static async Task<AggregateId> CreateSandboxProject(
        StateMachineHandler handler,
        string name,
        params string[] repositoryPaths
    )
    {
        var created = Assert.IsType<ProjectCreatedCommandResult>(
            await ExecuteAsUser(new CreateProjectCommand(handler)
            {
                ProjectName = name,
                ProjectDescription = "Sandbox test.",
                RepositoryPaths = repositoryPaths.ToList()
            })
        );

        return AggregateId.FromDatabaseGuid(created.ProjectId);
    }

    private static async Task<Guid> AddAction(
        StateMachineHandler handler,
        AggregateId projectId,
        string name,
        Guid permissionId
    ) =>
        Assert.IsType<HostActionAddedCommandResult>(await new AddHostActionCommand(handler)
        {
            ProjectId = projectId.Value, Name = name, PermissionId = permissionId, LuaScript = BuildLua
        }.Execute(Administrator)).ActionId;
}
