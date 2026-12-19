using ActionModule.Shared;
using ActionModule.Shared.Models;
using EventSourcing.Shared.Models;
using MemoryModule.Application.DTOs;
using MemoryModule.Persistence.Interfaces;

namespace MemoryModule.Application.Queries;

/// <summary>
/// Reads the chat text of one memory in conversation order, a page of
/// messages at a time. Hooks without text and raw payloads are left out so a
/// model gets only what was said. On request, the agent's progress comments
/// for the prompts of the page come back in a separate list.
/// </summary>
public sealed class GetMemoryConversationTextQuery(
    IMemoryConversationRepository conversationRepository,
    IMemorySummaryRepository summaryRepository
) : Query<MemoryConversationTextResult>
{
    public const int DefaultLimit = 10;
    public const int MaximumLimit = Pagination.MaximumPageSize;

    public required Guid MemoryId { get; set; }
    public int Offset { get; set; }
    public int Limit { get; set; } = DefaultLimit;

    /// <summary>Also return the progress comments the agent wrote during each turn.</summary>
    public bool IncludeProgressComments { get; set; }

    public override Task<bool> CanExecute(Executor executor) =>
        Task.FromResult(
            MemoryId != Guid.Empty
            && Offset is >= 0 and <= Pagination.MaximumOffset
            && Limit is >= 1 and <= MaximumLimit
        );

    protected override async Task<MemoryConversationTextResult> ExecuteInternal(
        Executor executor
    )
    {
        var page = await conversationRepository.GetText(
            AggregateId.FromDatabaseGuid(MemoryId),
            Offset,
            Limit
        );
        var commentaries = IncludeProgressComments
            ? await GetCommentaries(page)
            : [];

        var summary = await summaryRepository.Get(
            AggregateId.FromDatabaseGuid(MemoryId)
        );

        return new MemoryConversationTextResult(
            MemoryId,
            Offset,
            Limit,
            page.TotalCount,
            Offset + page.Messages.Count < page.TotalCount,
            page.Messages
                .Select(
                    message => new MemoryConversationTextMessageDto(
                        message.PromptId.Value,
                        message.Timestamp,
                        message.Role,
                        message.Message,
                        message.InputTokens,
                        message.CachedInputTokens,
                        message.CacheWriteInputTokens,
                        message.OutputTokens,
                        message.ReasoningOutputTokens
                    )
                )
                .ToList(),
            commentaries,
            summary?.InputTokens,
            summary?.CachedInputTokens,
            summary?.CacheWriteInputTokens,
            summary?.OutputTokens,
            summary?.ReasoningOutputTokens
        );
    }

    private async Task<List<MemoryConversationCommentaryDto>> GetCommentaries(
        MemoryConversationTextPage page
    )
    {
        var promptIds = page.Messages
            .Select(message => message.PromptId)
            .ToHashSet();
        var commentaries = await conversationRepository.GetCommentaries(
            AggregateId.FromDatabaseGuid(MemoryId),
            CancellationToken.None
        );

        return commentaries
            .Where(commentary => promptIds.Contains(commentary.PromptId))
            .Select(
                commentary => new MemoryConversationCommentaryDto(
                    commentary.PromptId.Value,
                    commentary.ItemId,
                    commentary.Timestamp,
                    commentary.Text
                )
            )
            .ToList();
    }
}
