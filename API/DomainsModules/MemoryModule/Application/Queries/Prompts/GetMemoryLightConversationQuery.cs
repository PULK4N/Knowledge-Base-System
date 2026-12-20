using System.Text.Json;
using ActionModule.Shared.Models;
using EventSourcing.Core;
using MemoryModule.Application.DTOs;
using MemoryModule.Domain;
using MemoryModule.Domain.Models;
using ProjectModule.Domain;

namespace MemoryModule.Application.Queries.Prompts;

/// <summary>
/// Returns every prompt of a memory with the readable text of each hook
/// record, its commentary as a separate list, and its counts, but no tool
/// calls or raw hook payloads. Hook records without conversation text come
/// back with role hook and empty text. The sandbox the session ran in comes
/// back with its project, read from the project the memory names.
/// </summary>
public sealed class GetMemoryLightConversationQuery(
    StateMachineHandler stateMachineHandler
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
            await FindSandboxTarget(memory),
            memory.TaskId?.Value,
            memory.RootTaskId?.Value,
            memory.TaskAssignmentTimes
                .Select(entry => new MemoryTaskRootDto(entry.Key.Value, entry.Value, entry.Key != memory.RootTaskId))
                .OrderBy(root => root.Archived)
                .ThenByDescending(root => root.AssignedAt)
                .ToList(),
            prompts.Select(ToDto).ToList()
        );
    }

    /// <summary>
    /// Null when the memory has no assigned sandbox, or its project no longer holds it.
    /// A sandbox ID read only from legacy hook payloads has no project, so it has no target.
    /// </summary>
    private async Task<MemorySandboxTargetDto?> FindSandboxTarget(MemoryStateData memory)
    {
        if (memory is not { ProjectId: { } projectId, SandboxId: { } sandboxId })
            return null;

        return await GetStateData(projectId.Value) is ProjectStateData { IsDeleted: false } project
            && project.Sandboxes.TryGetValue(sandboxId, out var sandbox)
                ? MemorySandboxTargetDto.FromProject(project, sandbox)
                : null;
    }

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
