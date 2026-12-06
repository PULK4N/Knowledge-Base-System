using System.Collections.Immutable;
using EventSourcing.Shared.Interfaces;
using EventSourcing.Shared.Models;
using IdentityModule.Domain.Events;
using ProjectModule.Shared;

namespace IdentityModule.Domain.Tests;

public sealed class AccountProjectPermissionsEventTests
{
    private static readonly AggregateId AccountId =
        AggregateId.FromDatabaseGuid(Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb"));
    private static readonly AggregateId FirstProjectId =
        AggregateId.FromDatabaseGuid(Guid.Parse("11111111-1111-1111-1111-111111111111"));
    private static readonly AggregateId SecondProjectId =
        AggregateId.FromDatabaseGuid(Guid.Parse("22222222-2222-2222-2222-222222222222"));
    private static readonly ProjectPermissionId Run = new(Guid.Parse("33333333-3333-3333-3333-333333333333"));
    private static readonly ProjectPermissionId Read = new(Guid.Parse("44444444-4444-4444-4444-444444444444"));

    private static AccountProjectPermissionsSetV1 Set(AggregateId projectId, params ProjectPermissionId[] permissionIds) =>
        new(projectId, [..permissionIds]);

    public static TheoryData<IEvent[], Dictionary<AggregateId, HashSet<ProjectPermissionId>>> Histories => new()
    {
        { [Set(FirstProjectId, Run)], new() { [FirstProjectId] = [Run] } },
        { [Set(FirstProjectId, Run), Set(FirstProjectId, Read)], new() { [FirstProjectId] = [Read] } },
        {
            [Set(FirstProjectId, Run), Set(SecondProjectId, Run, Read)],
            new() { [FirstProjectId] = [Run], [SecondProjectId] = [Run, Read] }
        },
        { [Set(FirstProjectId, Run), Set(FirstProjectId)], new() },
        { [Set(FirstProjectId)], new() }
    };

    [Theory]
    [MemberData(nameof(Histories))]
    public void ProjectPermissionsSet_KeepsTheSameGrantsAsTheProject(
        IEvent[] events,
        Dictionary<AggregateId, HashSet<ProjectPermissionId>> expected)
    {
        var account = IdentityStateMachine.Replay(AccountId,
            [new AgentCreatedV1("codex", "Codex", false, []), ..events]);

        Assert.Equal(expected.Keys.ToHashSet(), account.ProjectPermissions.Keys.ToHashSet());
        Assert.All(expected, project => Assert.Equal(project.Value, account.ProjectPermissions[project.Key]));
    }

    [Fact]
    public void AgentDeleted_MarksDeletedKeepsPermissionsAndFreesTheUserName()
    {
        var account = IdentityStateMachine.Replay(AccountId,
            new AgentCreatedV1("codex", "Codex", false, []),
            Set(FirstProjectId, Run),
            new AgentDeletedV1());

        Assert.True(account.IsDeleted);
        Assert.Equal([Run], account.ProjectPermissions[FirstProjectId]);
        Assert.Empty(IdentityStateMachine.Calculator().Calculate(
            IdentityStateMachine.Payloads(AccountId,
                new AgentCreatedV1("codex", "Codex", false, []),
                new AgentDeletedV1()),
            []).UniqueConstraints);
    }
}
