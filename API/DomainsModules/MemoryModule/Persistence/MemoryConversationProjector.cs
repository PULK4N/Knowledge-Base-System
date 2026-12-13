using System.Text.Json;
using EventSourcing.Shared.Interfaces;
using EventSourcing.Shared.Models;
using MemoryModule.Domain;
using MemoryModule.Domain.Models;
using MemoryModule.Persistence.Interfaces;

namespace MemoryModule.Persistence;

/// <summary>
/// Projects memories as readable conversations for the user interface. It is
/// kept separate from <see cref="MemorySearchProjector"/> because a reader
/// needs every hook in order with its raw payload available, while retrieval
/// needs chunked and embedded text.
/// </summary>
public sealed class MemoryConversationProjector(
    IMemoryConversationRepository repository
) : IProjector
{
    private static readonly JsonSerializerOptions PayloadOptions =
        new() { WriteIndented = true };

    public Task Update(List<StateInfo> stateInfos)
    {
        var memories = stateInfos
            .Select(stateInfo => stateInfo.StateData)
            .OfType<MemoryStateData>()
            .ToList();
        var messages = memories
            .Where(memory => !memory.IsDeleted)
            .SelectMany(
                memory => memory.ChatPrompts.Values
                    .OrderBy(prompt => prompt.PromptStartTimestamp)
                    .ThenBy(prompt => prompt.PromptId.Value)
                    .SelectMany(prompt => ToMessages(memory, prompt))
            )
            .ToList();

        return repository.Write(
            memories.Select(memory => memory.Id).Distinct().ToList(),
            messages
        );
    }

    private static IEnumerable<MemoryConversationMessage> ToMessages(
        MemoryStateData memory,
        ChatPrompt prompt
    ) =>
        PromptMessages.Build(prompt).Select(text => ToMessage(memory, prompt, text));

    private static MemoryConversationMessage ToMessage(
        MemoryStateData memory,
        ChatPrompt prompt,
        PromptHookText text
    ) =>
        new(
            memory.Id,
            memory.ThreadId,
            prompt.PromptId,
            text.HookIndex,
            prompt.PromptStartTimestamp,
            text.Hook.HookEventName,
            text.Role,
            text.Text,
            JsonSerializer.Serialize(text.Hook.Payload, PayloadOptions),
            prompt.InputTokens,
            prompt.CachedInputTokens,
            prompt.CacheWriteInputTokens,
            prompt.OutputTokens,
            prompt.ReasoningOutputTokens
        );
}
