using EventSourcing.Shared.Interfaces;
using EventSourcing.Shared.Models;
using IdentityModule.Shared;
using ProjectModule.Shared;
using SandboxModule.Domain.Events;
using SandboxModule.Shared;

namespace SandboxModule.Domain.Tests;

public sealed class SandboxEventTests
{
    private static readonly AggregateId RequestId = AggregateId.FromDatabaseGuid(
        Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb")
    );
    private static readonly ProjectId Project = new(Guid.Parse("11111111-1111-1111-1111-111111111111"));
    private static readonly HostActionId Action = new(Guid.Parse("22222222-2222-2222-2222-222222222222"));
    private static readonly UserId Agent = new(Guid.Parse("33333333-3333-3333-3333-333333333333"));
    private static readonly UserId Runner = new(Guid.Parse("44444444-4444-4444-4444-444444444444"));
    private static readonly Guid Thread = Guid.Parse("55555555-5555-5555-5555-555555555555");

    internal static HostActionRequestedV1 Requested() =>
        new(Project, Action, "build", "{\"target\":\"API\"}", "bash", "dotnet build", "/repo/one", Agent, Thread,
            ActionWeight.Heavy, TimeSpan.FromMinutes(5), true, "{actionName} {status}");

    [Fact]
    public void Requested_StoresTheBuiltScriptAndWhoAskedForIt()
    {
        var state = Replay(new HostActionRequestStateData(RequestId), Requested());

        Assert.True(state.IsCreated);
        Assert.Equal(HostActionRequestStatus.Requested, state.Status);
        Assert.Equal((Project, Action, "build"), (state.ProjectId, state.ActionId, state.ActionName));
        Assert.Equal(("bash", "dotnet build", "/repo/one"), (state.Shell, state.Script, state.RepositoryPath));
        Assert.Equal((Agent, Thread), (state.AgentId, state.SessionId));
        Assert.Equal((ActionWeight.Heavy, TimeSpan.FromMinutes(5), true), (state.Weight, state.Timeout, state.AutoCompact));
        Assert.Equal("{actionName} {status}", state.ResultMessage);
    }

    [Theory]
    [InlineData(HostActionOutcome.Succeeded, 0)]
    [InlineData(HostActionOutcome.CouldNotStart, null)]
    public void ClaimedThenCompleted_RecordsTheRunnerAndTheOutcome(HostActionOutcome outcome, int? exitCode)
    {
        var state = Replay(
            new HostActionRequestStateData(RequestId),
            Requested(),
            new HostActionClaimedV1(Runner),
            new HostActionCompletedV1(outcome, exitCode, 12.5, "/workspace/.sandbox/build_x/", ["output.log", "a.diff"])
        );

        Assert.Equal(HostActionRequestStatus.Completed, state.Status);
        Assert.Equal(Runner, state.RunnerId);
        Assert.NotNull(state.ClaimedAt);
        Assert.Equal((outcome, exitCode, 12.5), (state.Outcome!.Value, state.ExitCode, state.DurationSeconds));
        Assert.Equal("/workspace/.sandbox/build_x/", state.OutputDir);
        Assert.Equal(["output.log", "a.diff"], state.Files);
        Assert.NotNull(state.CompletedAt);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void MessageSent_StoresTheMessageAndItsThread(bool withThread)
    {
        var sandbox = new SandboxId(Guid.NewGuid());
        var state = Replay(
            new SandboxMessageStateData(RequestId),
            new SandboxMessageSentV1(Project, sandbox, Agent, withThread ? Thread : null, "build it")
        );

        Assert.True(state.IsCreated);
        Assert.Equal((Project, sandbox, Agent, "build it"), (state.ProjectId, state.SandboxId, state.AgentId, state.Text));
        Assert.Equal(withThread ? Thread : null, state.ThreadId);
    }

    internal static TState Replay<TState>(TState state, params IEvent[] events)
    {
        foreach (var eventData in events)
        {
            var payload = EventPayload.Create(
                EventExecutor.FromDatabaseGuid(Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa")),
                RequestId,
                "sandbox-request-state-machine",
                eventData
            );
            eventData.Apply(state!, payload.EventExecutionInfo);
        }

        return state;
    }
}
