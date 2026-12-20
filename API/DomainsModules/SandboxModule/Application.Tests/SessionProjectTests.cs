using System.Text.Json;
using ActionModule.Shared;
using ActionModule.Shared.Models;
using IdentityModule.Shared;
using MemoryModule.Application.Commands;
using MemoryModule.Domain;
using MemoryModule.Domain.Events;
using MemoryModule.Domain.Models;
using ProjectModule.Application.Commands;
using ProjectModule.Application.Models;
using ProjectModule.Shared;

namespace SandboxModule.Application.Tests;

/// <summary>Sessions outside a sandbox get the project of the mapped folder their hooks run in.</summary>
public sealed class SessionProjectTests
{
    [Theory]
    [InlineData("codex-prompt")]
    [InlineData("claude-prompt")]
    [InlineData("codex-tool")]
    [InlineData("claude-tool")]
    public async Task The_first_hook_in_a_mapped_folder_assigns_the_project_once(string kind)
    {
        var world = await SandboxTestWorld.Create(false);
        var thread = new ThreadId(Guid.NewGuid());

        await Hook(world, kind, thread, SandboxTestWorld.RepositoryPath + "/src").Execute(SandboxTestWorld.Administrator);
        await Hook(world, kind, thread, SandboxTestWorld.RepositoryPath).Execute(SandboxTestWorld.Administrator);

        var assignment = Assert.IsType<MemoryProjectAssignedV1>(
            Assert.Single(world.Store.EventsOf<MemoryProjectAssignedV1>()));
        Assert.Equal(world.ProjectId, assignment.ProjectId.Value);
        Assert.Equal(new ProjectId(world.ProjectId), (await Memory(world)).ProjectId);
    }

    [Fact]
    public async Task A_later_hook_assigns_the_project_when_the_first_folder_was_not_mapped()
    {
        var world = await SandboxTestWorld.Create(false);
        var thread = new ThreadId(Guid.NewGuid());

        await Hook(world, "codex-prompt", thread, "/elsewhere").Execute(SandboxTestWorld.Administrator);
        Assert.Null((await Memory(world)).ProjectId);
        await Hook(world, "codex-tool", thread, SandboxTestWorld.RepositoryPath).Execute(SandboxTestWorld.Administrator);

        Assert.Single(world.Store.EventsOf<MemoryProjectAssignedV1>());
        Assert.Equal(new ProjectId(world.ProjectId), (await Memory(world)).ProjectId);
    }

    [Fact]
    public async Task A_sandbox_session_gets_its_project_from_the_key_and_not_from_the_folder()
    {
        var world = await SandboxTestWorld.Create(false);
        var agent = new Executor
        {
            Id = world.Agent.Id,
            Permissions = [Permissions.MemoryWrite],
            SandboxSession = new SandboxSession(new ProjectId(world.ProjectId), new SandboxId(world.SandboxId))
        };
        var thread = new ThreadId(Guid.NewGuid());

        await Hook(world, "codex-prompt", thread, SandboxTestWorld.RepositoryPath).Execute(agent);
        await Hook(world, "codex-tool", thread, SandboxTestWorld.RepositoryPath).Execute(agent);

        Assert.Empty(world.Store.EventsOf<MemoryProjectAssignedV1>());
        Assert.Single(world.Store.EventsOf<MemorySandboxAssignedV1>());
        Assert.Equal(new ProjectId(world.ProjectId), (await Memory(world)).ProjectId);
    }

    [Fact]
    public async Task Migration_assigns_old_sessions_the_project_of_their_first_mapped_folder_and_can_be_repeated()
    {
        var world = await SandboxTestWorld.Create(false);
        var admin = SandboxTestWorld.Administrator;
        var single = new ThreadId(Guid.NewGuid());
        await Hook(world, "codex-prompt", single, "/repo/two").Execute(admin);
        await Hook(world, "claude-tool", single, "/repo/two/src").Execute(admin);
        var mixed = new ThreadId(Guid.NewGuid());
        await Hook(world, "codex-prompt", mixed, "/nowhere").Execute(admin);
        await Hook(world, "codex-prompt", mixed, "/repo/three/src").Execute(admin);
        await Hook(world, "codex-tool", mixed, "/repo/two").Execute(admin);
        await Hook(world, "claude-prompt", new ThreadId(Guid.NewGuid()), "/nowhere").Execute(admin);
        await Hook(world, "codex-prompt", new ThreadId(Guid.NewGuid()), SandboxTestWorld.RepositoryPath).Execute(admin);
        Assert.Single(world.Store.EventsOf<MemoryProjectAssignedV1>());

        await new AddRepositoryToProjectCommand(world.Handler) { ProjectId = world.ProjectId, RepositoryPath = "/repo/two" }
            .WithUserOrigin().Execute(admin);
        var other = (ProjectCreatedCommandResult)await new CreateProjectCommand(world.Handler)
        {
            ProjectName = "Other project", ProjectDescription = "Other.", RepositoryPaths = ["/repo/three"]
        }.WithUserOrigin().Execute(admin);
        Assert.NotEqual(world.ProjectId, other.ProjectId);

        var migrate = new MigrateMemoryProjectsCommand(world.Handler) { BatchSize = 3 };
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => migrate.Execute(world.Agent));
        var (scanned, assigned, alreadySet) = (0, 0, 0);
        var issues = new List<string>();
        do
        {
            var page = await migrate.Execute(admin);
            Assert.Equal(0, page.Failed);
            (scanned, assigned, alreadySet) = (scanned + page.Scanned, assigned + page.Assigned, alreadySet + page.AlreadySet);
            issues.AddRange(page.Issues.Values);
            migrate.Cursor = page.NextCursor;
        } while (migrate.Cursor is not null);

        Assert.Equal((4, 2, 1), (scanned, assigned, alreadySet));
        Assert.Equal(["No mapped path."], issues);
        Assert.Equal(new List<Guid> { world.ProjectId, world.ProjectId, other.ProjectId }.Order(),
            world.Store.EventsOf<MemoryProjectAssignedV1>()
                .Select(assignment => ((MemoryProjectAssignedV1)assignment).ProjectId.Value).Order());

        migrate.BatchSize = 10;
        var repeat = await migrate.Execute(admin);
        Assert.Equal((3, 1, 0), (repeat.AlreadySet, repeat.Skipped, repeat.Assigned));
        Assert.Equal(3, world.Store.EventsOf<MemoryProjectAssignedV1>().Count);
    }

    private static async Task<MemoryStateData> Memory(SandboxTestWorld world)
    {
        var mapping = Assert.IsType<SessionAggregateMapAddedV1>(
            Assert.Single(world.Store.EventsOf<SessionAggregateMapAddedV1>()));
        var state = await world.Handler.GetByAggregateId(mapping.MemoryAggregateId);
        return Assert.IsType<MemoryStateData>(state!.StateData);
    }

    private static IAction<MemoryModule.Application.Models.MemoryCommandResult> Hook(SandboxTestWorld world, string kind, ThreadId thread, string cwd)
    {
        var payload = JsonSerializer.SerializeToElement(new { cwd, prompt = "Check" });
        var prompt = new PromptId(Guid.NewGuid());
        return kind switch
        {
            "codex-prompt" => new RecordCodexPromptHookCommand(world.Handler, null!)
            {
                ThreadId = thread, PromptId = prompt, HookEventName = "UserPromptSubmit", Payload = payload
            },
            "claude-prompt" => new RecordClaudePromptHookCommand(world.Handler, null!)
            {
                ThreadId = thread, PromptId = prompt, HookEventName = "UserPromptSubmit", Payload = payload
            },
            "codex-tool" => new RecordCodexToolCallCommand(world.Handler)
            {
                ThreadId = thread, PromptId = prompt, ToolName = "Bash", ToolUseId = Guid.NewGuid().ToString(),
                Payload = payload
            },
            _ => new RecordClaudeToolCallCommand(world.Handler)
            {
                ThreadId = thread, PromptId = prompt, ToolName = "Bash", ToolUseId = Guid.NewGuid().ToString(),
                Payload = payload
            }
        };
    }
}
