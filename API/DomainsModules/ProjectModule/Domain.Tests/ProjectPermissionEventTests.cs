using System.Collections.Immutable;
using EventSourcing.Shared.Interfaces;
using EventSourcing.Shared.Models;
using ProjectModule.Domain.Events;
using ProjectModule.Shared;

namespace ProjectModule.Domain.Tests;

public sealed class ProjectPermissionEventTests
{
    private static readonly AggregateId ProjectId = AggregateId.FromDatabaseGuid(
        Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb")
    );
    private static readonly AggregateId AgentId = AggregateId.FromDatabaseGuid(
        Guid.Parse("cccccccc-cccc-cccc-cccc-cccccccccccc")
    );
    private static readonly ProjectPermissionId Run = new(Guid.Parse("11111111-1111-1111-1111-111111111111"));
    private static readonly ProjectPermissionId Read = new(Guid.Parse("22222222-2222-2222-2222-222222222222"));

    [Fact]
    public void PermissionAdded_AddsKeyUnderItsId()
    {
        var state = Replay(new ProjectPermissionAddedV1(Run, "reviews.run"), new ProjectPermissionAddedV1(Read, "reviews.read"));

        Assert.Equal(
            new Dictionary<ProjectPermissionId, string> { [Run] = "reviews.run", [Read] = "reviews.read" },
            state.Permissions
        );
        Assert.Empty(state.UserPermissions);
    }

    public static TheoryData<ImmutableArray<ProjectPermissionId>[], ProjectPermissionId[]?> GrantHistories => new()
    {
        { [[Run]], [Run] },
        { [[Run, Read]], [Run, Read] },
        { [[Run, Read], [Read]], [Read] },
        { [[Run], []], null }
    };

    [Theory]
    [MemberData(nameof(GrantHistories))]
    public void UserPermissionsSet_ReplacesTheAgentsSetAndEmptyRemovesTheAgent(
        ImmutableArray<ProjectPermissionId>[] sets,
        ProjectPermissionId[]? expected
    )
    {
        var state = Replay(
            new IEvent[] { new ProjectPermissionAddedV1(Run, "reviews.run"), new ProjectPermissionAddedV1(Read, "reviews.read") }
                .Concat(sets.Select(set => (IEvent)new ProjectUserPermissionsSetV1(AgentId, set)))
                .ToArray()
        );

        if (expected is null)
            Assert.False(state.UserPermissions.ContainsKey(AgentId));
        else
            Assert.Equal(expected.ToHashSet(), state.UserPermissions[AgentId]);
    }

    [Fact]
    public void PermissionRemoved_RemovesOnlyTheDefinition()
    {
        var state = Replay(
            new ProjectPermissionAddedV1(Run, "reviews.run"),
            new ProjectPermissionAddedV1(Read, "reviews.read"),
            new ProjectUserPermissionsSetV1(AgentId, [Run]),
            new ProjectPermissionRemovedV1(Run)
        );

        Assert.Equal([Read], state.Permissions.Keys);
        // The command clears the grants with ProjectUserPermissionsSetV1 in the same write.
        Assert.Equal([Run], state.UserPermissions[AgentId]);
    }

    [Theory]
    [InlineData(true, true, true)]
    [InlineData(true, false, false)]
    [InlineData(false, true, false)]
    public void HasPermission_IsTrueOnlyForAGrantedPermissionOfThatAgent(
        bool sameAgent,
        bool samePermission,
        bool expected
    )
    {
        var state = Replay(
            new ProjectPermissionAddedV1(Run, "reviews.run"),
            new ProjectPermissionAddedV1(Read, "reviews.read"),
            new ProjectUserPermissionsSetV1(AgentId, [Run])
        );
        var userId = sameAgent ? AgentId : ProjectId;

        Assert.Equal(expected, state.HasPermission(userId, samePermission ? Run : Read));
    }

    private static ProjectStateData Replay(params IEvent[] events)
    {
        var state = new ProjectStateData(ProjectId);
        foreach (var eventData in events)
        {
            var payload = EventPayload.Create(
                EventExecutor.FromDatabaseGuid(Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa")),
                ProjectId,
                "project-state-machine",
                eventData
            );
            eventData.Apply(state, payload.EventExecutionInfo);
        }

        return state;
    }
}
