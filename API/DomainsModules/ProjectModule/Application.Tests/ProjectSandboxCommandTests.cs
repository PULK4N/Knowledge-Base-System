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
        await ExecuteAsAdministrator(new CreateSandboxConfigurationCommand(handler)
        {
            ProjectId = projectId.Value, CoordinatorAgentId = agentId.Value
        });
        var permission = await AddPermission(handler, projectId, "sandbox.build");

        await ExecuteAsAdministrator(new SetSandboxAutoCreateCommand(handler) { ProjectId = projectId.Value, Enabled = true });
        var actionId = await AddAction(handler, projectId, "build", permission);
        await ExecuteAsAdministrator(new UpdateHostActionCommand(handler)
        {
            ProjectId = projectId.Value, ActionId = actionId, Name = "build", PermissionId = permission,
            LuaScript = BuildLua, Weight = ActionWeight.Heavy, TimeoutMinutes = 2, TimeoutSeconds = 30,
            AutoCompact = true, ToolResponse = "{actionName} queued", ResultMessage = "{actionName} {status}"
        });
        var sandboxId = Assert.IsType<SandboxAddedCommandResult>(await ExecuteAsAdministrator(new AddSandboxCommand(handler)
        {
            ProjectId = projectId.Value, AgentId = agentId.Value, AgentCli = AgentCli.Codex, RepositoryPath = " /repo/one "
        })).SandboxId;

        var configuration = await new GetProjectSandboxConfigurationQuery(CreateCalculator(), eventStore)
        {
            ProjectId = projectId.Value
        }.Execute(Administrator);

        Assert.NotNull(configuration);
        Assert.Equal(agentId.Value, configuration.CoordinatorAgentId);
        Assert.True(configuration.AutoCreateSandboxes);
        var action = Assert.Single(configuration.Actions);
        Assert.Equal((actionId, "build", ActionWeight.Heavy, 2, 30, true), (action.Id, action.Name, action.Weight,
            action.TimeoutMinutes, action.TimeoutSeconds, action.AutoCompact));
        Assert.Equal(permission, action.PermissionId);
        var sandbox = Assert.Single(configuration.Sandboxes);
        Assert.Equal((sandboxId, agentId.Value, "/repo/one"), (sandbox.Id, sandbox.AgentId, sandbox.RepositoryPath));
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public async Task HostActionInterrupt_IsSavedOnAddAndUpdateAndReadBack(bool added, bool updated)
    {
        var eventStore = new CapturingEventStoreWithOutbox();
        var handler = CreateHandler(eventStore);
        var projectId = await CreateSandboxProject(handler, "Interrupt", "/repo/one");
        var permission = await AddPermission(handler, projectId, "sandbox.build");
        var query = new GetProjectSandboxConfigurationQuery(CreateCalculator(), eventStore) { ProjectId = projectId.Value };

        var actionId = Assert.IsType<HostActionAddedCommandResult>(await ExecuteAsAdministrator(new AddHostActionCommand(handler)
        {
            ProjectId = projectId.Value, Name = "build", PermissionId = permission, LuaScript = BuildLua,
            Interrupt = added
        })).ActionId;
        Assert.Equal(added, ProjectState(eventStore, projectId).HostActions[new(actionId)].Interrupt);
        Assert.Equal(added, Assert.Single((await query.Execute(Administrator))!.Actions).Interrupt);

        await ExecuteAsAdministrator(new UpdateHostActionCommand(handler)
        {
            ProjectId = projectId.Value, ActionId = actionId, Name = "build", PermissionId = permission,
            LuaScript = BuildLua, Interrupt = updated
        });
        Assert.Equal(updated, ProjectState(eventStore, projectId).HostActions[new(actionId)].Interrupt);
        Assert.Equal(updated, Assert.Single((await query.Execute(Administrator))!.Actions).Interrupt);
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

        await ExecuteAsAdministrator(new RemoveHostActionCommand(handler) { ProjectId = projectId.Value, ActionId = actionId });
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

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => ExecuteAsAdministrator(new AddHostActionCommand(handler)
        {
            ProjectId = projectId.Value, Name = "build", PermissionId = permission, ArgsSchema = schema, LuaScript = lua
        }));

        Assert.Contains(expected, error.Message);
        Assert.Equal(writeCount, eventStore.WriteCount);
    }

    [Fact]
    public async Task SandboxForAnAccountThatIsNotAnAgent_IsRejected()
    {
        var eventStore = new CapturingEventStoreWithOutbox();
        var handler = CreateHandler(eventStore);
        var projectId = await CreateSandboxProject(handler, "No agent", "/repo/one");

        await Assert.ThrowsAsync<InvalidOperationException>(() => ExecuteAsAdministrator(new CreateSandboxConfigurationCommand(handler)
        {
            ProjectId = projectId.Value, CoordinatorAgentId = Guid.NewGuid()
        }));
    }

    [Fact]
    public async Task SandboxesAreUpdatedAndRemoved()
    {
        var eventStore = new CapturingEventStoreWithOutbox();
        var handler = CreateHandler(eventStore);
        var projectId = await CreateSandboxProject(handler, "Sandbox edits", "/repo/one", "/repo/two");
        var agentId = await CreateAgent(handler, "codex");
        await ExecuteAsAdministrator(new CreateSandboxConfigurationCommand(handler)
        {
            ProjectId = projectId.Value, CoordinatorAgentId = agentId.Value
        });
        var sandboxId = Assert.IsType<SandboxAddedCommandResult>(await ExecuteAsAdministrator(new AddSandboxCommand(handler)
        {
            ProjectId = projectId.Value, AgentId = agentId.Value, RepositoryPath = "/repo/one"
        })).SandboxId;

        await ExecuteAsAdministrator(new UpdateSandboxCommand(handler)
        {
            ProjectId = projectId.Value, SandboxId = sandboxId, AgentId = agentId.Value, RepositoryPath = "/repo/two"
        });
        Assert.Equal("/repo/two", ProjectState(eventStore, projectId).Sandboxes[new(sandboxId)].RepositoryPath);

        await ExecuteAsAdministrator(new RemoveSandboxCommand(handler) { ProjectId = projectId.Value, SandboxId = sandboxId });
        Assert.Empty(ProjectState(eventStore, projectId).Sandboxes);
    }

    [Theory]
    [InlineData("projects.write", false)]
    [InlineData("sandbox.write", true)]
    public async Task SandboxConfigurationCommandsAndQuery_NeedSandboxWrite(string permission, bool authorized)
    {
        var agent = new Executor
        {
            Id = EventExecutor.FromDatabaseGuid(Guid.NewGuid()),
            Permissions = [new Permission(permission)]
        };
        List<Func<Executor, Task<bool>>> checks =
        [
            new SetSandboxAutoCreateCommand(null!) { ProjectId = Guid.NewGuid() }.IsAuthorized,
            new AddHostActionCommand(null!) { ProjectId = Guid.NewGuid() }.IsAuthorized,
            new UpdateHostActionCommand(null!) { ProjectId = Guid.NewGuid() }.IsAuthorized,
            new RemoveHostActionCommand(null!) { ProjectId = Guid.NewGuid() }.IsAuthorized,
            new AddSandboxCommand(null!) { ProjectId = Guid.NewGuid() }.IsAuthorized,
            new UpdateSandboxCommand(null!) { ProjectId = Guid.NewGuid() }.IsAuthorized,
            new RemoveSandboxCommand(null!) { ProjectId = Guid.NewGuid() }.IsAuthorized,
            new GetProjectSandboxConfigurationQuery(null!, null!) { ProjectId = Guid.NewGuid() }.IsAuthorized
        ];

        foreach (var check in checks)
        {
            Assert.Equal(authorized, await check(agent));
            Assert.True(await check(Administrator));
        }
    }

    [Fact]
    public async Task SandboxChangeFromAnAgent_NeedsItsSession()
    {
        var eventStore = new CapturingEventStoreWithOutbox();
        var handler = CreateHandler(eventStore);
        var projectId = await CreateSandboxProject(handler, "Sandbox session project", "/repo/one");

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            new SetSandboxAutoCreateCommand(handler) { ProjectId = projectId.Value, Enabled = true }
                .Execute(Administrator));

        Assert.Equal("A session ID is required.", error.Message);
        Assert.False(ProjectState(eventStore, projectId).AutoCreateSandboxes);
    }

    [Fact]
    public async Task SandboxConfiguration_ListsTheProjectPermissions()
    {
        var eventStore = new CapturingEventStoreWithOutbox();
        var handler = CreateHandler(eventStore);
        var projectId = await CreateSandboxProject(handler, "Sandbox permissions project", "/repo/one");
        var build = await AddPermission(handler, projectId, "build.run");
        var commit = await AddPermission(handler, projectId, "commit.run");

        var configuration = await new GetProjectSandboxConfigurationQuery(CreateCalculator(), eventStore)
        {
            ProjectId = projectId.Value
        }.Execute(Administrator);

        Assert.Equal(
            [(build, "build.run"), (commit, "commit.run")],
            configuration!.Permissions.Select(permission => (permission.Id, permission.Key)));
    }

    [Fact]
    public async Task ResetSkipsNewConfigurationsAndRunsOnlyOnce()
    {
        var store = new CapturingEventStoreWithOutbox();
        var handler = CreateHandler(store);
        var id = await CreateSandboxProject(handler, "Legacy", "/repo");
        var agent = await CreateAgent(handler, "coordinator");
        await handler.ExecuteEvents(EventPayload.Create(Administrator.Id, id,
            SharedModule.Constants.StateMachineIds.Project,
            new Domain.Events.SandboxAutoCreateSetV1(true)));
        var projects = new StubPolicyProjectSummaryRepository();
        projects.Projects.Add(new(id.Value, "Legacy", ["/repo"]));
        var reset = new ResetLegacySandboxesCommand(projects, handler);
        Assert.False(await reset.IsAuthorized(new Executor { Id = Administrator.Id }));
        Assert.Equal(1, await reset.Execute(Administrator));
        Assert.Equal(0, await reset.Execute(Administrator));
        await ExecuteAsAdministrator(new CreateSandboxConfigurationCommand(handler)
        {
            ProjectId = id.Value, CoordinatorAgentId = agent.Value
        });
        for (var sandboxIndex = 0; sandboxIndex < 2; sandboxIndex++)
            await ExecuteAsAdministrator(new AddSandboxCommand(handler)
            {
                ProjectId = id.Value, RepositoryPath = "/repo"
            });
        Assert.Equal(0, await reset.Execute(Administrator));
        var state = ProjectState(store, id);
        Assert.Equal(2, state.Sandboxes.Count);
        Assert.Equal(agent.Value, state.SandboxConfiguration!.CoordinatorAgentId.Value);
    }

    private static Task<object> ExecuteAsAdministrator(ProjectCommand command)
    {
        command.UseUserOrigin();
        return command.Execute(Administrator);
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
        Assert.IsType<HostActionAddedCommandResult>(await ExecuteAsAdministrator(new AddHostActionCommand(handler)
        {
            ProjectId = projectId.Value, Name = name, PermissionId = permissionId, LuaScript = BuildLua
        })).ActionId;
}
