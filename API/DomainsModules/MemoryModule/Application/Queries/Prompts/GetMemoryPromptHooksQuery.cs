using System.Text.Json;
using ActionModule.Shared.Models;
using EventSourcing.Core;
using MemoryModule.Application.DTOs;

namespace MemoryModule.Application.Queries.Prompts;

/// <summary>
/// Returns the raw hook payloads of one prompt.
/// </summary>
public sealed class GetMemoryPromptHooksQuery(
    StateMachineHandler stateMachineHandler
) : MemoryStateQuery<List<MemoryPromptHookDto>?>(stateMachineHandler)
{
    private static readonly JsonSerializerOptions PayloadOptions =
        new() { WriteIndented = true };

    public required Guid PromptId { get; set; }

    protected override async Task<List<MemoryPromptHookDto>?> ExecuteInternal(
        Executor executor
    )
    {
        var prompt = await GetPrompt(PromptId);

        return prompt?.PromptHookRecords
            .Select(
                (hook, index) => new MemoryPromptHookDto(
                    index,
                    hook.HookEventName,
                    JsonSerializer.Serialize(hook.Payload, PayloadOptions)
                )
            )
            .ToList();
    }
}
