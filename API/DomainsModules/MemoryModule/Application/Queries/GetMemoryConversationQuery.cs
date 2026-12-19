using ActionModule.Shared;
using ActionModule.Shared.Models;
using EventSourcing.Shared.Models;
using MemoryModule.Application.DTOs;
using MemoryModule.Persistence.Interfaces;

namespace MemoryModule.Application.Queries;

/// <summary>
/// Reads a whole conversation for the user interface. It composes the two
/// read models the interface needs and, unlike the retrieval queries, applies
/// no token budget because the reader pages through the chat itself.
/// </summary>
public sealed class GetMemoryConversationQuery(
    IMemoryConversationRepository conversationRepository,
    IMemoryToolCallRepository toolCallRepository,
    IMemorySummaryRepository summaryRepository
) : Query<MemoryConversationDto?>
{
    public required Guid MemoryId { get; set; }

    public override Task<bool> CanExecute(Executor executor) =>
        Task.FromResult(MemoryId != Guid.Empty);

    protected override async Task<MemoryConversationDto?> ExecuteInternal(
        Executor executor
    )
    {
        var aggregateId = AggregateId.FromDatabaseGuid(MemoryId);
        var messages = await conversationRepository.Get(aggregateId);
        var commentaries = await conversationRepository.GetCommentaries(
            aggregateId,
            CancellationToken.None
        );
        var toolCalls = await toolCallRepository.Get(aggregateId);
        var summary = await summaryRepository.Get(aggregateId);

        if (messages.Count == 0 && summary is null)
            return null;

        return new MemoryConversationDto(
            MemoryId,
            summary?.ThreadId.Value
                ?? messages.FirstOrDefault()?.ThreadId.Value
                ?? Guid.Empty,
            summary?.SessionTitle ?? string.Empty,
            summary?.Summary ?? string.Empty,
            summary?.SummaryTimestamp,
            summary?.FirstPromptTimestamp,
            summary?.LastPromptTimestamp,
            messages.Select(ToDto).ToList(),
            commentaries.Select(ToDto).ToList(),
            toolCalls.Select(ToDto).ToList(),
            summary?.InputTokens,
            summary?.CachedInputTokens,
            summary?.CacheWriteInputTokens,
            summary?.OutputTokens,
            summary?.ReasoningOutputTokens
        );
    }

    private static MemoryConversationMessageDto ToDto(
        MemoryConversationMessage message
    ) =>
        new(
            message.PromptId.Value,
            message.HookIndex,
            message.Timestamp,
            message.HookEventName,
            message.Role,
            message.Message,
            message.PayloadJson,
            message.InputTokens,
            message.CachedInputTokens,
            message.CacheWriteInputTokens,
            message.OutputTokens,
            message.ReasoningOutputTokens
        );

    private static MemoryConversationCommentaryDto ToDto(
        MemoryConversationCommentary commentary
    ) =>
        new(
            commentary.PromptId.Value,
            commentary.ItemId,
            commentary.Timestamp,
            commentary.Text
        );

    private static MemoryToolCallDto ToDto(MemoryToolCall toolCall) =>
        new(
            toolCall.PromptId.Value,
            toolCall.ToolCallIndex,
            toolCall.Timestamp,
            toolCall.ToolName,
            toolCall.ToolUseId,
            toolCall.Description,
            toolCall.PayloadJson
        );
}
