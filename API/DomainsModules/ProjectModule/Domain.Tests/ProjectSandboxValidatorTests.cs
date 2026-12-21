using EventSourcing.Shared.Interfaces;
using EventSourcing.Shared.Models;
using IdentityModule.Shared;
using ProjectModule.Domain.Events;
using ProjectModule.Domain.Models;
using ProjectModule.Domain.Validators;
using ProjectModule.Shared;
using Shared.Interfaces;

namespace ProjectModule.Domain.Tests;

public sealed class ProjectSandboxValidatorTests
{
    private static readonly AggregateId ProjectId = AggregateId.FromDatabaseGuid(
        Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb")
    );
    private static readonly HostActionId Build = new(Guid.Parse("11111111-1111-1111-1111-111111111111"));
    private static readonly HostActionId Other = new(Guid.Parse("22222222-2222-2222-2222-222222222222"));
    private static readonly SandboxId Coder = new(Guid.Parse("33333333-3333-3333-3333-333333333333"));
    private static readonly SandboxId NewSandbox = new(Guid.Parse("44444444-4444-4444-4444-444444444444"));
    private static readonly ProjectPermissionId Run = new(Guid.Parse("55555555-5555-5555-5555-555555555555"));
    private static readonly ProjectPermissionId Unknown = new(Guid.Parse("77777777-7777-7777-7777-777777777777"));
    private static readonly UserId Agent = new(Guid.Parse("66666666-6666-6666-6666-666666666666"));
    private static readonly UserId OtherAgent = new(Guid.Parse("88888888-8888-8888-8888-888888888888"));
    private static readonly TimeSpan ThirtyMinutes = TimeSpan.FromMinutes(30);

    public static TheoryData<IPreEventValidator, IEvent, string?> Cases => new()
    {
        { new HostActionMustNotExistValidator(), Added(Other, "test"), null },
        { new HostActionMustNotExistValidator(), Added(Build, "test"), "already exists" },

        { new HostActionMustExistValidator(), Updated(Build, "build"), null },
        { new HostActionMustExistValidator(), new HostActionRemovedV1(Other), "does not exist" },

        { new HostActionNameValidator(), Added(Other, "git_diff-2"), null },
        { new HostActionNameValidator(), Added(Other, "Git Diff"), "lowercase letters" },
        { new HostActionNameValidator(), Added(Other, ""), "lowercase letters" },
        { new HostActionNameValidator(), Added(Other, new string('a', 65)), "lowercase letters" },

        { new HostActionNameMustBeUniqueValidator(), Added(Other, "test"), null },
        { new HostActionNameMustBeUniqueValidator(), Updated(Build, "build"), null },
        { new HostActionNameMustBeUniqueValidator(), Added(Other, "build"), "already has the host action" },

        { new HostActionPermissionMustExistValidator(), Added(Other, "test"), null },
        { new HostActionPermissionMustExistValidator(), Added(Other, "test", Unknown), "does not exist" },

        { new HostActionTimeoutMustBePositiveValidator(), Added(Other, "test"), null },
        { new HostActionTimeoutMustBePositiveValidator(), Added(Other, "test", timeout: TimeSpan.Zero), "longer than zero" },

        { new HostActionMustNotExistValidator(), AddedV2(Other, "test", Run, ThirtyMinutes), null },
        { new HostActionMustNotExistValidator(), AddedV2(Build, "test", Run, ThirtyMinutes), "already exists" },
        { new HostActionMustExistValidator(), UpdatedV2(Build, "build", Run, ThirtyMinutes), null },
        { new HostActionMustExistValidator(), UpdatedV2(Other, "build", Run, ThirtyMinutes), "does not exist" },
        { new HostActionNameValidator(), AddedV2(Other, "Git Diff", Run, ThirtyMinutes), "lowercase letters" },
        { new HostActionNameValidator(), UpdatedV2(Build, "Git Diff", Run, ThirtyMinutes), "lowercase letters" },
        { new HostActionNameMustBeUniqueValidator(), AddedV2(Other, "build", Run, ThirtyMinutes), "already has the host action" },
        { new HostActionNameMustBeUniqueValidator(), UpdatedV2(Build, "build", Run, ThirtyMinutes), null },
        { new HostActionPermissionMustExistValidator(), AddedV2(Other, "test", Unknown, ThirtyMinutes), "does not exist" },
        { new HostActionPermissionMustExistValidator(), UpdatedV2(Build, "build", Unknown, ThirtyMinutes), "does not exist" },
        { new HostActionTimeoutMustBePositiveValidator(), AddedV2(Other, "test", Run, TimeSpan.Zero), "longer than zero" },
        { new HostActionTimeoutMustBePositiveValidator(), UpdatedV2(Build, "build", Run, TimeSpan.Zero), "longer than zero" },

        { new SandboxMustNotExistValidator(), new SandboxAddedV1(NewSandbox, OtherAgent, AgentCli.Codex, "/repo/one"), null },
        { new SandboxMustNotExistValidator(), new SandboxAddedV1(Coder, OtherAgent, AgentCli.Codex, "/repo/one"), "already exists" },

        { new SandboxMustExistValidator(), new SandboxRemovedV1(Coder), null },
        { new SandboxMustExistValidator(), new SandboxUpdatedV1(NewSandbox, Agent, AgentCli.Codex, "/repo/one"), "does not exist" },

        { new SandboxRepositoryMustBeInProjectValidator(), new SandboxAddedV1(NewSandbox, OtherAgent, AgentCli.Codex, "/repo/one"), null },
        { new SandboxRepositoryMustBeInProjectValidator(), new SandboxAddedV1(NewSandbox, OtherAgent, AgentCli.Codex, "/repo/other"), "not one of the project's repository paths" },

        { new SandboxAgentMustBeUniqueValidator(), new SandboxAddedV1(NewSandbox, OtherAgent, AgentCli.Codex, "/repo/one"), null },
        { new SandboxAgentMustBeUniqueValidator(), new SandboxUpdatedV1(Coder, Agent, AgentCli.Codex, "/repo/one"), null },
        { new SandboxAgentMustBeUniqueValidator(), new SandboxAddedV1(NewSandbox, Agent, AgentCli.Codex, "/repo/one"), "already runs in another sandbox" }
    };

    [Theory]
    [MemberData(nameof(Cases))]
    public void Validator_AcceptsOrRejectsAgainstAProjectWithOneActionAndOneSandbox(
        IPreEventValidator validator,
        IEvent eventData,
        string? expectedReason
    )
    {
        var state = new ProjectStateData(ProjectId) { ProjectName = "Project", RepositoryPaths = ["/repo/one"] };
        state.Permissions[Run] = "sandbox.build";
        state.HostActions[Build] = new HostAction { Id = Build, Name = "build", PermissionId = Run };
        state.SetSandboxCoordinator(Agent);
        state.Sandboxes[Coder] = new Sandbox { Id = Coder, AgentId = Agent, RepositoryPath = "/repo/one" };

        var result = validator.Validate(
            state,
            EventPayload.Create(
                EventExecutor.FromDatabaseGuid(Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa")),
                ProjectId,
                "project-state-machine",
                eventData
            )
        );

        Assert.Equal(expectedReason is null, result.Succeded);
        if (expectedReason is not null)
            Assert.Contains(expectedReason, result.FailureReason);
    }

    private static HostActionAddedV1 Added(
        HostActionId id,
        string name,
        ProjectPermissionId? permissionId = null,
        TimeSpan? timeout = null
    ) =>
        new(id, name, "", "{}", "", permissionId ?? Run, ActionWeight.None, timeout ?? TimeSpan.FromMinutes(30),
            false, "", "");

    private static HostActionUpdatedV1 Updated(HostActionId id, string name) =>
        new(id, name, "", "{}", "", Run, ActionWeight.None, TimeSpan.FromMinutes(30), false, "", "");

    private static HostActionAddedV2 AddedV2(
        HostActionId id,
        string name,
        ProjectPermissionId permissionId,
        TimeSpan timeout
    ) =>
        new(id, name, "", "{}", "", permissionId, ActionWeight.None, timeout, false, true, "", "");

    private static HostActionUpdatedV2 UpdatedV2(
        HostActionId id,
        string name,
        ProjectPermissionId permissionId,
        TimeSpan timeout
    ) =>
        new(id, name, "", "{}", "", permissionId, ActionWeight.None, timeout, false, true, "", "");
}
