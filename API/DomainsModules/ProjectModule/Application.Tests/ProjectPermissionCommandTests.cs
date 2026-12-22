using ActionModule.Shared.Models;
using EventSourcing.Core;
using EventSourcing.Shared.Exceptions;
using EventSourcing.Shared.Models;
using IdentityModule.Application.Commands;
using IdentityModule.Domain;
using IdentityModule.Domain.Events;
using ProjectModule.Application.Commands;
using ProjectModule.Application.Models;
using ProjectModule.Application.ProjectPermissions;
using ProjectModule.Application.Queries;
using ProjectModule.Domain;
using ProjectModule.Shared;
using StateMachineIds = SharedModule.Constants.StateMachineIds;

namespace ProjectModule.Application.Tests;

public sealed partial class ProjectCommandTests
{
    private static readonly Executor Administrator = new()
    {
        Id = EventExecutor.FromDatabaseGuid(Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa")),
        IsAdministrator = true
    };

    [Fact]
    public async Task ProjectPermissions_AreAddedGrantedAndReadBack()
    {
        var eventStore = new CapturingEventStoreWithOutbox();
        var handler = CreateHandler(eventStore);
        var projectId = await CreateProject(handler, "Permissions project");
        var agentId = await CreateAgent(handler, "codex");
        var run = await AddPermission(handler, projectId, " reviews.run ");
        var read = await AddPermission(handler, projectId, "reviews.read");

        await SetUserPermissions(handler, projectId, agentId, [run, read, run]);

        var project = ProjectState(eventStore, projectId);
        Assert.Equal("reviews.run", project.Permissions[ProjectPermissionId.FromDatabaseGuid(run)]);
        Assert.Equal(
            new HashSet<ProjectPermissionId> { new(run), new(read) },
            project.UserPermissions[agentId]
        );
        Assert.Equal(
            project.UserPermissions[agentId],
            AccountState(eventStore, agentId).ProjectPermissions[projectId]
        );

        var permissions = await new GetProjectPermissionsQuery(CreateCalculator(), eventStore)
        {
            ProjectId = projectId.Value
        }.Execute(Administrator);

        Assert.NotNull(permissions);
        Assert.Equal(["reviews.read", "reviews.run"], permissions.Permissions.Select(permission => permission.Key));
        var user = Assert.Single(permissions.Users);
        Assert.Equal(agentId.Value, user.UserId);
        Assert.Equal(new[] { run, read }.Order(), user.PermissionIds);
    }

    [Fact]
    public async Task SettingNoPermissions_RemovesTheAgentOnBothSides()
    {
        var eventStore = new CapturingEventStoreWithOutbox();
        var handler = CreateHandler(eventStore);
        var projectId = await CreateProject(handler, "Cleared project");
        var agentId = await CreateAgent(handler, "codex");
        var run = await AddPermission(handler, projectId, "reviews.run");
        await SetUserPermissions(handler, projectId, agentId, [run]);

        await SetUserPermissions(handler, projectId, agentId, []);

        Assert.False(ProjectState(eventStore, projectId).UserPermissions.ContainsKey(agentId));
        Assert.Empty(AccountState(eventStore, agentId).ProjectPermissions);
    }

    public enum RejectedGrant
    {
        DuplicateKey,
        UnknownPermission,
        Administrator,
        UnknownAccount,
        DeletedAgent
    }

    [Theory]
    [InlineData(RejectedGrant.DuplicateKey, "already has the permission")]
    [InlineData(RejectedGrant.UnknownPermission, "Unknown project permissions")]
    [InlineData(RejectedGrant.Administrator, "not an agent")]
    [InlineData(RejectedGrant.UnknownAccount, "must be configured as an initialization event")]
    [InlineData(RejectedGrant.DeletedAgent, "deleted")]
    public async Task ProjectPermissionWrites_AreRejectedWithoutWrite(RejectedGrant rejected, string expectedReason)
    {
        var eventStore = new CapturingEventStoreWithOutbox();
        var handler = CreateHandler(eventStore);
        var projectId = await CreateProject(handler, "Rejected permissions project");
        var run = await AddPermission(handler, projectId, "reviews.run");
        var agentId = await CreateAgent(handler, "codex");
        var administratorId = AggregateId.New();
        await handler.ExecuteEvents(EventPayload.Create(Administrator.Id, administratorId,
            StateMachineIds.Identity, new AdministratorCreatedV1("admin")));
        if (rejected == RejectedGrant.DeletedAgent)
            await DeleteAgent(handler, agentId);
        var writeCount = eventStore.WriteCount;

        Func<Task> write = rejected switch
        {
            RejectedGrant.DuplicateKey => () => AddPermission(handler, projectId, "Reviews.Run"),
            RejectedGrant.UnknownPermission => () => SetUserPermissions(handler, projectId, agentId, [Guid.NewGuid()]),
            RejectedGrant.Administrator => () => SetUserPermissions(handler, projectId, administratorId, [run]),
            RejectedGrant.UnknownAccount => () => SetUserPermissions(handler, projectId, AggregateId.New(), [run]),
            _ => () => SetUserPermissions(handler, projectId, agentId, [run])
        };

        var exception = await Assert.ThrowsAsync<EventValidationException>(write);

        Assert.Contains(expectedReason, exception.Message);
        Assert.Equal(writeCount, eventStore.WriteCount);
    }

    [Fact]
    public async Task RemovingAPermission_TakesItFromEveryAgentOnBothSides()
    {
        var eventStore = new CapturingEventStoreWithOutbox();
        var handler = CreateHandler(eventStore);
        var projectId = await CreateProject(handler, "Removed permission project");
        var agentId = await CreateAgent(handler, "codex");
        var otherAgentId = await CreateAgent(handler, "claude");
        var untouchedAgentId = await CreateAgent(handler, "gemini");
        var run = await AddPermission(handler, projectId, "reviews.run");
        var read = await AddPermission(handler, projectId, "reviews.read");
        await SetUserPermissions(handler, projectId, agentId, [run]);
        await SetUserPermissions(handler, projectId, otherAgentId, [run, read]);
        await SetUserPermissions(handler, projectId, untouchedAgentId, [read]);
        var untouchedEvents = eventStore.GetStoredEvents(untouchedAgentId).Count;

        await new RemoveProjectPermissionCommand(handler)
        {
            ProjectId = projectId.Value,
            PermissionId = run
        }.Execute(Administrator);

        var project = ProjectState(eventStore, projectId);
        Assert.Equal([new ProjectPermissionId(read)], project.Permissions.Keys);
        Assert.False(project.UserPermissions.ContainsKey(agentId));
        Assert.Empty(AccountState(eventStore, agentId).ProjectPermissions);
        Assert.Equal([new ProjectPermissionId(read)], project.UserPermissions[otherAgentId]);
        Assert.Equal([new ProjectPermissionId(read)], AccountState(eventStore, otherAgentId).ProjectPermissions[projectId]);
        Assert.Equal(untouchedEvents, eventStore.GetStoredEvents(untouchedAgentId).Count);

        await ExecuteAsUser(new DeleteProjectCommand(handler) { ProjectId = projectId.Value });

        Assert.True(ProjectState(eventStore, projectId).IsDeleted);
        Assert.All(
            [otherAgentId, untouchedAgentId],
            accountId => Assert.Empty(AccountState(eventStore, accountId).ProjectPermissions)
        );
    }

    [Fact]
    public async Task DeletingAnAgent_ClearsItsPermissionsOnEveryProject()
    {
        var eventStore = new CapturingEventStoreWithOutbox();
        var handler = CreateHandler(eventStore);
        var firstProjectId = await CreateProject(handler, "First agent project");
        var secondProjectId = await CreateProject(handler, "Second agent project");
        var agentId = await CreateAgent(handler, "codex");
        var otherAgentId = await CreateAgent(handler, "claude");
        var firstRun = await AddPermission(handler, firstProjectId, "reviews.run");
        var secondRun = await AddPermission(handler, secondProjectId, "reviews.run");
        await SetUserPermissions(handler, firstProjectId, agentId, [firstRun]);
        await SetUserPermissions(handler, secondProjectId, agentId, [secondRun]);
        await SetUserPermissions(handler, secondProjectId, otherAgentId, [secondRun]);

        await DeleteAgent(handler, agentId);

        Assert.True(AccountState(eventStore, agentId).IsDeleted);
        Assert.False(ProjectState(eventStore, firstProjectId).UserPermissions.ContainsKey(agentId));
        var secondProject = ProjectState(eventStore, secondProjectId);
        Assert.False(secondProject.UserPermissions.ContainsKey(agentId));
        Assert.Equal([new ProjectPermissionId(secondRun)], secondProject.UserPermissions[otherAgentId]);

        await ExecuteAsUser(new DeleteProjectCommand(handler) { ProjectId = secondProjectId.Value });
        Assert.True(ProjectState(eventStore, secondProjectId).IsDeleted);
    }

    [Fact]
    public async Task DeletingAnAgentWithoutProjects_DeletesTheAgentAndInvalidatesStaleDelegations()
    {
        var eventStore = new CapturingEventStoreWithOutbox();
        var handler = CreateHandler(eventStore);
        var agentId = await CreateAgent(handler, "codex");

        await DeleteAgent(handler, agentId);

        Assert.True(AccountState(eventStore, agentId).IsDeleted);
        Assert.Equal(2, eventStore.LastWritten.Count);
        Assert.IsType<AgentDeletedV1>(eventStore.LastWritten[agentId].LastExecutedPayloads.Single().EventData);
        Assert.IsType<AgentRemovedFromCoordinationV1>(eventStore.LastWritten[IdentityModule.Application.AgentCoordination.Id]
            .LastExecutedPayloads.Single().EventData);
    }

    [Fact]
    public async Task ProjectPermissionActions_AreForTheAdministratorOnly()
    {
        var agent = new Executor
        {
            Id = EventExecutor.FromDatabaseGuid(Guid.NewGuid()),
            Permissions = [IdentityModule.Shared.Permissions.ProjectsWrite, IdentityModule.Shared.Permissions.ProjectsRead]
        };
        var projectId = Guid.NewGuid();
        var actions = new ActionModule.Shared.IAction[]
        {
            new AddProjectPermissionCommand(null!) { ProjectId = projectId, Key = "reviews.run" },
            new RemoveProjectPermissionCommand(null!) { ProjectId = projectId, PermissionId = Guid.NewGuid() },
            new SetProjectUserPermissionsCommand(null!) { ProjectId = projectId, UserId = Guid.NewGuid() },
            new GetProjectPermissionsQuery(null!, null!) { ProjectId = projectId },
            new DeleteAgentCommand(null!, null!) { AgentId = Guid.NewGuid() }
        };

        foreach (var action in actions)
        {
            Assert.False(await action.IsAuthorized(agent));
            Assert.True(await action.IsAuthorized(Administrator));
        }
    }

    [Theory]
    [InlineData(false, true, true)]
    [InlineData(false, false, false)]
    [InlineData(true, false, true)]
    public void ProjectPermissionCheck_PassesGrantedAgentsAndAdministrators(
        bool isAdministrator,
        bool granted,
        bool expected
    )
    {
        var agentGuid = Guid.NewGuid();
        var permissionId = new ProjectPermissionId(Guid.NewGuid());
        var project = new ProjectStateData(AggregateId.New());
        project.Permissions[permissionId] = "reviews.run";
        if (granted)
            project.UserPermissions[AggregateId.FromDatabaseGuid(agentGuid)] = [permissionId];
        var executor = new Executor
        {
            Id = EventExecutor.FromDatabaseGuid(agentGuid),
            IsAdministrator = isAdministrator
        };

        Assert.Equal(expected, ProjectPermissionCheck.Has(executor, project, permissionId));
    }

    private static async Task<AggregateId> CreateAgent(StateMachineHandler handler, string userName)
    {
        var agentId = AggregateId.New();
        await handler.ExecuteEvents(EventPayload.Create(Administrator.Id, agentId,
            StateMachineIds.Identity, new AgentCreatedV1(userName, userName, false, [])));
        return agentId;
    }

    private static async Task<Guid> AddPermission(StateMachineHandler handler, AggregateId projectId, string key)
    {
        var result = await new AddProjectPermissionCommand(handler)
        {
            ProjectId = projectId.Value,
            Key = key
        }.Execute(Administrator);

        return Assert.IsType<ProjectPermissionAddedCommandResult>(result).PermissionId;
    }

    private static Task<object> SetUserPermissions(
        StateMachineHandler handler,
        AggregateId projectId,
        AggregateId userId,
        List<Guid> permissionIds
    ) =>
        new SetProjectUserPermissionsCommand(handler)
        {
            ProjectId = projectId.Value,
            UserId = userId.Value,
            PermissionIds = permissionIds
        }.Execute(Administrator);

    private static Task<bool> DeleteAgent(StateMachineHandler handler, AggregateId agentId) =>
        new DeleteAgentCommand(handler, new StubPolicyProjectSummaryRepository()) { AgentId = agentId.Value }
            .Execute(Administrator);

    private static AccountStateData AccountState(CapturingEventStoreWithOutbox eventStore, AggregateId accountId) =>
        Replay<AccountStateData>(eventStore, accountId);
}
