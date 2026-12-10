using EventSourcing.Shared.Interfaces;
using EventSourcing.Shared.Models;
using IdentityModule.Shared;
using ProjectModule.Domain.Events;
using ProjectModule.Shared;

namespace ProjectModule.Domain.Tests;

public sealed class ProjectSandboxEventTests
{
    private static readonly AggregateId ProjectId = AggregateId.FromDatabaseGuid(
        Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb")
    );
    private static readonly HostActionId Build = new(Guid.Parse("11111111-1111-1111-1111-111111111111"));
    private static readonly HostActionId Diff = new(Guid.Parse("22222222-2222-2222-2222-222222222222"));
    private static readonly SandboxId Coder = new(Guid.Parse("33333333-3333-3333-3333-333333333333"));
    private static readonly SandboxId Reviewer = new(Guid.Parse("44444444-4444-4444-4444-444444444444"));
    private static readonly ProjectPermissionId Run = new(Guid.Parse("55555555-5555-5555-5555-555555555555"));
    private static readonly UserId Agent = new(Guid.Parse("66666666-6666-6666-6666-666666666666"));

    [Theory]
    [InlineData(new[] { true }, true)]
    [InlineData(new[] { true, false }, false)]
    [InlineData(new bool[0], false)]
    public void AutoCreateSet_KeepsTheLastValue(bool[] values, bool expected)
    {
        var state = Replay(values.Select(value => (IEvent)new SandboxAutoCreateSetV1(value)).ToArray());

        Assert.Equal(expected, state.AutoCreateSandboxes);
    }

    [Fact]
    public void HostActionAdded_StoresEveryField()
    {
        var state = Replay(Added(Build, "build"));

        var action = state.HostActions[Build];
        Assert.Equal(Build, action.Id);
        Assert.Equal("build", action.Name);
        Assert.Equal("Builds the API", action.Description);
        Assert.Equal("{\"type\":\"object\"}", action.ArgsSchema);
        Assert.Equal("function build(args, ctx) end", action.LuaScript);
        Assert.Equal(Run, action.PermissionId);
        Assert.Equal(ActionWeight.Heavy, action.Weight);
        Assert.Equal(TimeSpan.FromSeconds(90), action.Timeout);
        Assert.True(action.AutoCompact);
        Assert.False(action.Interrupt);
        Assert.Equal("{actionName} queued", action.ToolResponse);
        Assert.Equal("{actionName} {status}", action.ResultMessage);
    }

    [Fact]
    public void HostActionUpdated_ReplacesTheActionAndRemovedDropsOnlyThatOne()
    {
        var state = Replay(
            Added(Build, "build"),
            Added(Diff, "git_diff"),
            new HostActionUpdatedV1(Build, "build_api", "Other", "{}", "x", Run,
                ActionWeight.None, TimeSpan.FromMinutes(30), false, "a", "b"),
            new HostActionRemovedV1(Diff)
        );

        var action = Assert.Single(state.HostActions).Value;
        Assert.Equal("build_api", action.Name);
        Assert.Equal(ActionWeight.None, action.Weight);
        Assert.False(action.AutoCompact);
    }

    [Fact]
    public void HostActionAddedV2_StoresEveryFieldWithInterrupt()
    {
        var state = Replay(new HostActionAddedV2(Build, "build", "Builds the API", "{\"type\":\"object\"}",
            "function build(args, ctx) end", Run, ActionWeight.Heavy, TimeSpan.FromSeconds(90), true, true,
            "{actionName} queued", "{actionName} {status}"));

        var action = state.HostActions[Build];
        Assert.Equal(Build, action.Id);
        Assert.Equal("build", action.Name);
        Assert.Equal("Builds the API", action.Description);
        Assert.Equal("{\"type\":\"object\"}", action.ArgsSchema);
        Assert.Equal("function build(args, ctx) end", action.LuaScript);
        Assert.Equal(Run, action.PermissionId);
        Assert.Equal(ActionWeight.Heavy, action.Weight);
        Assert.Equal(TimeSpan.FromSeconds(90), action.Timeout);
        Assert.True(action.AutoCompact);
        Assert.True(action.Interrupt);
        Assert.Equal("{actionName} queued", action.ToolResponse);
        Assert.Equal("{actionName} {status}", action.ResultMessage);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void HostActionUpdatedV2_SetsInterrupt(bool interrupt)
    {
        var state = Replay(
            Added(Build, "build"),
            new HostActionUpdatedV2(Build, "build_api", "Other", "{}", "x", Run,
                ActionWeight.None, TimeSpan.FromMinutes(30), false, interrupt, "a", "b")
        );

        var action = state.HostActions[Build];
        Assert.Equal("build_api", action.Name);
        Assert.Equal(interrupt, action.Interrupt);
    }

    [Fact]
    public void HostActionUpdatedV1_ClearsInterrupt()
    {
        var state = Replay(
            new HostActionAddedV2(Build, "build", "", "{}", "x", Run, ActionWeight.None,
                TimeSpan.FromMinutes(30), false, true, "", ""),
            new HostActionUpdatedV1(Build, "build", "", "{}", "x", Run,
                ActionWeight.None, TimeSpan.FromMinutes(30), false, "", "")
        );

        Assert.False(state.HostActions[Build].Interrupt);
    }

    [Fact]
    public void Sandboxes_AreAddedUpdatedAndRemoved()
    {
        var state = Replay(
            new SandboxAddedV1(Coder, Agent, AgentCli.Codex, "/repo/one"),
            new SandboxAddedV1(Reviewer, Agent, AgentCli.Codex, "/repo/two"),
            new SandboxUpdatedV1(Coder, Agent, AgentCli.Codex, "/repo/three"),
            new SandboxRemovedV1(Reviewer)
        );

        var sandbox = Assert.Single(state.Sandboxes).Value;
        Assert.Equal(Coder, sandbox.Id);
        Assert.Equal(Agent, sandbox.AgentId);
        Assert.Equal(AgentCli.Codex, sandbox.AgentCli);
        Assert.Equal("/repo/three", sandbox.RepositoryPath);
    }

    private static HostActionAddedV1 Added(HostActionId id, string name) =>
        new(id, name, "Builds the API", "{\"type\":\"object\"}", "function build(args, ctx) end", Run,
            ActionWeight.Heavy, TimeSpan.FromSeconds(90), true, "{actionName} queued", "{actionName} {status}");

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
