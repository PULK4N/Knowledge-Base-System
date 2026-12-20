using System.Text.Json;
using ActionModule.API;
using ActionModule.Shared;
using MemoryModule.API.Mapping;
using MemoryModule.API.Requests;
using MemoryModule.Application.Commands;
using MemoryModule.Application.Models;
using MemoryModule.Domain.Models;
using Microsoft.AspNetCore.Mvc;

namespace MemoryModule.API.Controllers;

[ApiController]
[Route("api/memory")]
public sealed class MemoryController(
    IExecutorProvider executorProvider
) : ActionController(executorProvider)
{
    [HttpPost("codex/prompt-hooks")]
    public async Task<ActionResult<MemoryCommandResult>> RecordPromptHook(
        [FromBody] JsonElement payload,
        [FromServices] RecordCodexPromptHookCommand command
    )
    {
        payload.MapTo(command);

        return Ok(await Execute(command));
    }

    [HttpPost("codex/tool-calls")]
    public async Task<ActionResult<MemoryCommandResult>> RecordToolCall(
        [FromBody] JsonElement payload,
        [FromServices] RecordCodexToolCallCommand command
    )
    {
        payload.MapTo(command);

        return Ok(await Execute(command));
    }

    /// <summary>
    /// Receives a Codex commentary message, the progress note a sandbox agent
    /// writes during a turn, from the supervisor's memory queue.
    /// </summary>
    [HttpPost("codex/commentary")]
    public async Task<ActionResult<MemoryCommandResult>> RecordCommentary(
        [FromBody] JsonElement payload,
        [FromServices] RecordCodexCommentaryCommand command
    )
    {
        payload.MapTo(command);

        return Ok(await Execute(command));
    }

    [HttpPost("claude/prompt-hooks")]
    public async Task<ActionResult<MemoryCommandResult>> RecordClaudePromptHook(
        [FromBody] JsonElement payload,
        [FromServices] RecordClaudePromptHookCommand command
    )
    {
        payload.MapTo(command);

        return Ok(await Execute(command));
    }

    [HttpPost("claude/tool-calls")]
    public async Task<ActionResult<MemoryCommandResult>> RecordClaudeToolCall(
        [FromBody] JsonElement payload,
        [FromServices] RecordClaudeToolCallCommand command
    )
    {
        payload.MapTo(command);

        return Ok(await Execute(command));
    }

    [HttpPut("sessions/{sessionId:guid}/prompts/{promptId:guid}/model")]
    public async Task<ActionResult<MemoryCommandResult>> SetPromptModel(
        Guid sessionId,
        Guid promptId,
        [FromBody] SetPromptModelRequest body,
        [FromServices] SetPromptModelCommand command
    )
    {
        command.ThreadId = new ThreadId(sessionId);
        command.PromptId = new PromptId(promptId);
        command.Model = body.Model;

        return Ok(await Execute(command));
    }

    [HttpPut("claude/sessions/{sessionId:guid}/prompts/{promptId:guid}/usage")]
    public async Task<ActionResult<MemoryCommandResult>> SetClaudePromptUsage(
        Guid sessionId,
        Guid promptId,
        [FromBody] JsonElement body,
        [FromServices] SetClaudePromptUsageCommand command
    )
    {
        command.ThreadId = new ThreadId(sessionId);
        command.PromptId = new PromptId(promptId);
        body.MapTo(command);

        return Ok(await Execute(command));
    }

    [HttpPut("codex/sessions/{sessionId:guid}/prompts/{promptId:guid}/usage")]
    public async Task<ActionResult<MemoryCommandResult>> SetCodexPromptUsage(
        Guid sessionId,
        Guid promptId,
        [FromBody] JsonElement body,
        [FromServices] SetCodexPromptUsageCommand command
    )
    {
        command.ThreadId = new ThreadId(sessionId);
        command.PromptId = new PromptId(promptId);
        body.MapTo(command);

        return Ok(await Execute(command));
    }

    [HttpPost("sandbox-migrations")]
    public async Task<ActionResult<SandboxMigrationResult>> MigrateSandboxes(
        [FromBody] SandboxMigrationRequest body,
        [FromServices] MigrateMemorySandboxesCommand command
    )
    {
        command.BatchSize = body.BatchSize;
        command.Cursor = body.Cursor;
        return Ok(await Execute(command));
    }

    [HttpPost("project-migrations")]
    public async Task<ActionResult<SandboxMigrationResult>> MigrateProjects(
        [FromBody] SandboxMigrationRequest body,
        [FromServices] MigrateMemoryProjectsCommand command
    )
    {
        command.BatchSize = body.BatchSize;
        command.Cursor = body.Cursor;
        return Ok(await Execute(command));
    }

    [HttpPost("codex/migrations")]
    public async Task<ActionResult<MemoryCommandResult>> Migrate(
        [FromBody] CodexMemoryMigrationRequest body,
        [FromServices] MigrateCodexMemoryCommand command
    )
    {
        body.MapTo(command);

        return Ok(await Execute(command));
    }
}
