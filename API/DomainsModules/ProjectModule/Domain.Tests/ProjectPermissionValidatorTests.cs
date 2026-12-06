using EventSourcing.Shared.Interfaces;
using EventSourcing.Shared.Models;
using ProjectModule.Domain.Events;
using ProjectModule.Shared;
using ProjectModule.Domain.Validators;
using Shared.Interfaces;

namespace ProjectModule.Domain.Tests;

public sealed class ProjectPermissionValidatorTests
{
    private static readonly AggregateId ProjectId = AggregateId.FromDatabaseGuid(
        Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb")
    );
    private static readonly AggregateId AgentId = AggregateId.FromDatabaseGuid(
        Guid.Parse("cccccccc-cccc-cccc-cccc-cccccccccccc")
    );
    private static readonly ProjectPermissionId Run = new(Guid.Parse("11111111-1111-1111-1111-111111111111"));
    private static readonly ProjectPermissionId Other = new(Guid.Parse("22222222-2222-2222-2222-222222222222"));

    public static TheoryData<IPreEventValidator, IEvent, string?> Cases => new()
    {
        { new ProjectPermissionKeyRequiredValidator(), new ProjectPermissionAddedV1(Other, "reviews.read"), null },
        { new ProjectPermissionKeyRequiredValidator(), new ProjectPermissionAddedV1(Other, " "), "needs a key" },

        { new ProjectPermissionMustNotExistValidator(), new ProjectPermissionAddedV1(Other, "reviews.read"), null },
        { new ProjectPermissionMustNotExistValidator(), new ProjectPermissionAddedV1(Run, "reviews.read"), "already exists" },

        { new ProjectPermissionKeyMustBeUniqueValidator(), new ProjectPermissionAddedV1(Other, "reviews.read"), null },
        { new ProjectPermissionKeyMustBeUniqueValidator(), new ProjectPermissionAddedV1(Other, " Reviews.RUN "), "already has the permission" },

        { new ProjectPermissionMustExistValidator(), new ProjectPermissionRemovedV1(Run), null },
        { new ProjectPermissionMustExistValidator(), new ProjectPermissionRemovedV1(Other), "does not exist" },

        { new ProjectUserPermissionsMustExistValidator(), new ProjectUserPermissionsSetV1(AgentId, [Run]), null },
        { new ProjectUserPermissionsMustExistValidator(), new ProjectUserPermissionsSetV1(AgentId, []), null },
        { new ProjectUserPermissionsMustExistValidator(), new ProjectUserPermissionsSetV1(AgentId, [Run, Other]), "Unknown project permissions" }
    };

    [Theory]
    [MemberData(nameof(Cases))]
    public void Validator_AcceptsOrRejectsAgainstAProjectWithOnePermission(
        IPreEventValidator validator,
        IEvent eventData,
        string? expectedReason
    )
    {
        var state = new ProjectStateData(ProjectId) { ProjectName = "Project" };
        state.Permissions[Run] = "reviews.run";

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
}
