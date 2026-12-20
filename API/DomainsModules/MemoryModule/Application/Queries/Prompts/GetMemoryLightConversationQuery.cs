using System.Text.Json;
using ActionModule.Shared.Models;
using EventSourcing.Core;
using MemoryModule.Application.DTOs;
using MemoryModule.Domain.Models;
using ProjectModule.Shared;

namespace MemoryModule.Application.Queries.Prompts;

/// <summary>
/// Returns every prompt of a memory with the readable text of each hook
/// record, its commentary as a separate list, and its counts, but no tool
/// calls or raw hook payloads. Hook records without conversation text come
/// back with role hook and empty text. The sandbox the session ran in comes
/// back with its project, so the web app can reply without searching for it.
/// </summary>
public sealed class GetMemoryLightConversationQuery(
    StateMachineHandler stateMachineHandler,
    ISandboxTargets sandboxTargets
) : MemoryStateQuery<MemoryLightConversationDto?>(stateMachineHandler)
{
    /// <summary>Disable after all containers and historical memories have been migrated.</summary>
    public bool ReadLegacySandboxId { get; set; } = true;

    private const string SandboxIdPropertyName = "kb_sandbox_id";

    protected override async Task<MemoryLightConversationDto?> ExecuteInternal(
        Executor executor
    )
    {
        var memory = await GetMemory();
        if (memory is null)
            return null;

        var prompts = memory.ChatPrompts.Values
            .OrderBy(prompt => prompt.PromptStartTimestamp)
            .ThenBy(prompt => prompt.PromptId.Value)
            .ToList();

        var sandboxId = memory.SandboxId?.Value.ToString()
            ?? (ReadLegacySandboxId ? FindSandboxId(prompts) : null);

        return new MemoryLightConversationDto(
            MemoryId,
            memory.ThreadId.Value,
            memory.SessionTitle,
            memory.ChatSummary.Summary,
            sandboxId,
            await FindSandboxTarget(sandboxId),
            prompts.Select(ToDto).ToList()
        );
    }

    /// <summary>Null when the session names no sandbox, or one that no project holds any more.</summary>
    private async Task<MemorySandboxTargetDto?> FindSandboxTarget(string? sandboxId) =>
        Guid.TryParse(sandboxId, out var id)
        && await sandboxTargets.Find(new SandboxId(id)) is { } target
            ? MemorySandboxTargetDto.FromTarget(target)
            : null;

    /// <summary>
    /// A session recorded inside a sandbox container has its sandbox ID in
    /// the hook payloads; the web app replies to that sandbox.
    /// </summary>
    private static string? FindSandboxId(List<ChatPrompt> prompts) =>
        prompts
            .SelectMany(prompt => prompt.PromptHookRecords)
            .Select(hook =>
                hook.Payload.ValueKind == JsonValueKind.Object
                && hook.Payload.TryGetProperty(SandboxIdPropertyName, out var sandboxId)
                && sandboxId.ValueKind == JsonValueKind.String
                    ? sandboxId.GetString()
                    : null)
            .FirstOrDefault(sandboxId => !string.IsNullOrEmpty(sandboxId));

    private static MemoryLightPromptDto ToDto(ChatPrompt prompt) =>
        new(
            prompt.PromptId.Value,
            prompt.PromptStartTimestamp,
            prompt.Model,
            prompt.InputTokens,
            prompt.CachedInputTokens,
            prompt.CacheWriteInputTokens,
            prompt.OutputTokens,
            prompt.ReasoningOutputTokens,
            PromptMessages.Build(prompt)
                .Select(
                    text => new MemoryLightMessageDto(
                        text.HookIndex,
                        text.Hook.HookEventName,
                        text.Role,
                        text.Text
                    )
                )
                .ToList(),
            prompt.Commentaries
                .Select(
                    commentary => new MemoryCommentaryDto(
                        commentary.ItemId,
                        commentary.Timestamp,
                        commentary.Text
                    )
                )
                .ToList(),
            prompt.ToolCalls.Count,
            prompt.PromptHookRecords.Count
        );
}
