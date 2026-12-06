using EventSourcing.Shared.Interfaces;
using EventSourcing.Shared.Models;
using IdentityModule.Shared;
using ProjectModule.Shared;
using SandboxModule.Domain.Events;
using SandboxModule.Domain.Validators;
using SandboxModule.Shared;
using Shared.Interfaces;

namespace SandboxModule.Domain.Tests;

public sealed class SandboxValidatorTests
{
    private static readonly AggregateId Id = AggregateId.FromDatabaseGuid(Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb"));
    private static readonly UserId Runner = new(Guid.Parse("44444444-4444-4444-4444-444444444444"));

    public enum Stage { New, Requested, Claimed, Completed }

    public static TheoryData<IPreEventValidator, Stage, string?> RequestCases => new()
    {
        { new HostActionRequestMustNotExistValidator(), Stage.New, null },
        { new HostActionRequestMustNotExistValidator(), Stage.Requested, "already exists" },

        { new HostActionRequestMustBeRequestedValidator(), Stage.Requested, null },
        { new HostActionRequestMustBeRequestedValidator(), Stage.New, "does not exist" },
        { new HostActionRequestMustBeRequestedValidator(), Stage.Claimed, "is claimed, not requested" },

        { new HostActionRequestMustBeClaimedValidator(), Stage.Claimed, null },
        { new HostActionRequestMustBeClaimedValidator(), Stage.Requested, "is requested, not claimed" },
        { new HostActionRequestMustBeClaimedValidator(), Stage.Completed, "is completed, not claimed" }
    };

    [Theory]
    [MemberData(nameof(RequestCases))]
    public void RequestValidator_FollowsTheRequestThroughItsStages(
        IPreEventValidator validator,
        Stage stage,
        string? expectedReason
    )
    {
        var events = new List<IEvent>();
        if (stage >= Stage.Requested) events.Add(SandboxEventTests.Requested());
        if (stage >= Stage.Claimed) events.Add(new HostActionClaimedV1(Runner));
        if (stage >= Stage.Completed)
            events.Add(new HostActionCompletedV1(HostActionOutcome.Succeeded, 0, 1, "/workspace/.sandbox/x/", []));
        var state = SandboxEventTests.Replay(new HostActionRequestStateData(Id), events.ToArray());

        AssertResult(validator.Validate(state, Payload(new HostActionClaimedV1(Runner))), expectedReason);
    }

    [Theory]
    [InlineData(false, "build it", null)]
    [InlineData(false, "  ", "needs text")]
    [InlineData(true, "build it", "already exists")]
    public void MessageValidators_RejectEmptyTextAndASecondMessageOnTheSameAggregate(
        bool exists,
        string text,
        string? expectedReason
    )
    {
        var state = new SandboxMessageStateData(Id) { IsCreated = exists };
        var payload = Payload(new SandboxMessageSentV1(new ProjectId(Guid.NewGuid()), new SandboxId(Guid.NewGuid()),
            new UserId(Guid.NewGuid()), null, text));

        var results = new IPreEventValidator[]
            {
                new SandboxMessageMustNotExistValidator(), new SandboxMessageTextRequiredValidator()
            }
            .Select(validator => validator.Validate(state, payload))
            .ToList();

        var failed = results.FirstOrDefault(result => !result.Succeded);
        Assert.Equal(expectedReason is null, failed is null);
        if (expectedReason is not null)
            Assert.Contains(expectedReason, failed!.FailureReason);
    }

    private static EventPayload Payload(IEvent eventData) =>
        EventPayload.Create(
            EventExecutor.FromDatabaseGuid(Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa")),
            Id,
            "sandbox-request-state-machine",
            eventData
        );

    private static void AssertResult(EventValidationResult result, string? expectedReason)
    {
        Assert.Equal(expectedReason is null, result.Succeded);
        if (expectedReason is not null)
            Assert.Contains(expectedReason, result.FailureReason);
    }
}
