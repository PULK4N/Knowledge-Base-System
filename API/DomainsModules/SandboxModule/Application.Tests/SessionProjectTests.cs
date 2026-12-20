using System.Text.Json;
using ActionModule.Shared;
using ActionModule.Shared.Models;
using IdentityModule.Shared;
using MemoryModule.Application.Commands;
using MemoryModule.Domain;
using MemoryModule.Domain.Events;
using MemoryModule.Domain.Models;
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
