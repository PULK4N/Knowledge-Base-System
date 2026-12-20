using System.Text.Json;
using ActionModule.Shared.Models;
using IdentityModule.Shared;
using MemoryModule.Application.Commands;
using MemoryModule.Application.Queries.Prompts;
using MemoryModule.Domain.Events;
using MemoryModule.Domain.Models;
using ProjectModule.Shared;

namespace SandboxModule.Application.Tests;

public sealed class SandboxMemoryTests
{
    private static Executor ManagedAgent(SandboxTestWorld world) => new()
    {
        Id = world.Agent.Id,
        Permissions = [Permissions.MemoryWrite],
        SandboxSession = new SandboxSession(new ProjectId(world.ProjectId), new SandboxId(world.SandboxId))
    };

    [Theory]
    [InlineData("prompt")]
    [InlineData("tool")]
    [InlineData("commentary")]
    public async Task First_hook_assigns_ownership_and_later_payloads_cannot_replace_it(string kind)
    {
        var world = await SandboxTestWorld.Create(false);
        var agent = ManagedAgent(world);
        var thread = new ThreadId(Guid.NewGuid());
        var prompt = new PromptId(Guid.NewGuid());
        MemoryCommand first = kind switch
        {
            "tool" => new RecordCodexToolCallCommand(world.Handler)
            {
                ThreadId = thread, PromptId = prompt, ToolName = "Read", ToolUseId = "1",
                Payload = JsonSerializer.SerializeToElement(new { })
            },
            "commentary" => new RecordCodexCommentaryCommand(world.Handler)
            {
                ThreadId = thread, PromptId = prompt, ItemId = "1", Text = "Checking"
            },
            _ => Hook(world, thread, Guid.NewGuid().ToString())
        };

        await first.Execute(agent);
        var mapping = Assert.IsType<SessionAggregateMapAddedV1>(
            Assert.Single(world.Store.EventsOf<SessionAggregateMapAddedV1>()));
        Assert.Single(world.Store.EventsOf<MemorySandboxAssignedV1>());
        await Hook(world, thread, Guid.NewGuid().ToString()).Execute(agent);

        var conversation = await new GetMemoryLightConversationQuery(world.Handler)
        {
            MemoryId = mapping.MemoryAggregateId.Value
        }.Execute(SandboxTestWorld.Administrator);
        Assert.Equal(world.SandboxId.ToString(), conversation!.SandboxId);
        Assert.Equal((world.ProjectId, world.SandboxId, SandboxTestWorld.RepositoryPath),
            (conversation.SandboxTarget!.ProjectId, conversation.SandboxTarget.Sandbox.Id,
                conversation.SandboxTarget.Sandbox.RepositoryPath));
        Assert.Single(world.Store.EventsOf<MemorySandboxAssignedV1>());
    }

    [Fact]
    public async Task Migration_pages_through_history_and_can_be_repeated()
    {
        var world = await SandboxTestWorld.Create(false);
        var admin = SandboxTestWorld.Administrator;
        var historicalId = world.SandboxId.ToString();
        var thread = new ThreadId(Guid.NewGuid());
        await Hook(world, thread, historicalId).Execute(admin);
        await Hook(world, thread, historicalId).Execute(admin);
        await Hook(world, thread, "").Execute(admin);
        var conflict = new ThreadId(Guid.NewGuid());
        await Hook(world, conflict, historicalId).Execute(admin);
        await Hook(world, conflict, Guid.NewGuid().ToString()).Execute(admin);
        await Hook(world, new ThreadId(Guid.NewGuid()), "oneoff-123").Execute(admin);
        await Hook(world, new ThreadId(Guid.NewGuid()), null).Execute(admin);
        await Hook(world, new ThreadId(Guid.NewGuid()), Guid.NewGuid().ToString()).Execute(admin);
        await Hook(world, new ThreadId(Guid.NewGuid()), historicalId).Execute(ManagedAgent(world));

        var migrate = new MigrateMemorySandboxesCommand(world.Handler, Summaries(world)) { BatchSize = 2 };
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => migrate.Execute(ManagedAgent(world)));
        var previous = world.Store.Written.Count;
        var assigned = 0;
        var issues = new Dictionary<Guid, string>();
        var scanned = 0;
        do
        {
            var page = await migrate.Execute(admin);
            Assert.InRange(page.Scanned, 1, 2);
            Assert.Equal(0, page.Failed);
            assigned += page.Assigned;
            scanned += page.Scanned;
            foreach (var (id, issue) in page.Issues)
                issues.Add(id, issue);
            migrate.Cursor = page.NextCursor;
        } while (migrate.Cursor is not null);

        Assert.Equal(6, scanned);
        Assert.Equal(1, assigned);
        Assert.Equal(4, issues.Count);
        Assert.Contains("Conflicting sandbox IDs.", issues.Values);
        Assert.Contains("Invalid sandbox ID.", issues.Values);
        Assert.Contains("No sandbox ID.", issues.Values);
        Assert.Contains("No project holds the sandbox.", issues.Values);
        var assignment = Assert.IsType<MemorySandboxAssignedV1>(Assert.Single(world.Store.Written.Skip(previous)).EventData);
        Assert.Equal((world.ProjectId, historicalId), (assignment.ProjectId.Value, assignment.SandboxId.Value.ToString()));

        migrate.BatchSize = 10;
        var repeat = await migrate.Execute(admin);
        Assert.Equal((2, 4, 0), (repeat.AlreadySet, repeat.Skipped, repeat.Assigned));
        Assert.Equal(previous + 1, world.Store.Written.Count);
    }

    [Fact]
    public async Task Migration_preserves_a_competing_assignment()
    {
        var world = await SandboxTestWorld.Create(false);
        var thread = new ThreadId(Guid.NewGuid());
        await Hook(world, thread, world.SandboxId.ToString()).Execute(SandboxTestWorld.Administrator);
        var winner = new SandboxId(Guid.NewGuid());
        world.Store.ConcurrentAssignment = winner;

        var result = await new MigrateMemorySandboxesCommand(world.Handler, Summaries(world)) { BatchSize = 1 }
            .Execute(SandboxTestWorld.Administrator);

        Assert.Equal((1, 0, 0), (result.AlreadySet, result.Assigned, result.Failed));
        Assert.Empty(world.Store.EventsOf<MemorySandboxAssignedV1>());
        var mapping = Assert.IsType<SessionAggregateMapAddedV1>(Assert.Single(world.Store.EventsOf<SessionAggregateMapAddedV1>()));
        var state = await world.Handler.GetByAggregateId(mapping.MemoryAggregateId);
        Assert.Equal(winner, Assert.IsType<MemoryModule.Domain.MemoryStateData>(state!.StateData).SandboxId);
    }

    private static SandboxMessageAndQueueTests.StubProjectSummaries Summaries(SandboxTestWorld world) =>
        new(Guid.NewGuid(), world.ProjectId);

    private static RecordCodexPromptHookCommand Hook(SandboxTestWorld world, ThreadId thread, string? id) =>
        new(world.Handler, null!)
        {
            ThreadId = thread, PromptId = new PromptId(Guid.NewGuid()), HookEventName = "UserPromptSubmit",
            Payload = JsonSerializer.SerializeToElement(new { prompt = "Check", kb_sandbox_id = id })
        };
}
