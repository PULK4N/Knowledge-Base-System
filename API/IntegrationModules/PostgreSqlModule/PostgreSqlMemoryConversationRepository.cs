using EventSourcing.Persistence;
using EventSourcing.Shared.Models;
using MemoryModule.Domain.Models;
using MemoryModule.Persistence.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace PostgreSqlModule;

internal sealed class PostgreSqlMemoryConversationRepository(
    EventSourcingDbContext dbContext
) : IMemoryConversationRepository
{
    public async Task<List<MemoryConversationMessage>> Get(
        AggregateId memoryAggregateId,
        CancellationToken cancellationToken = default
    )
    {
        var entries = await dbContext.Set<MemoryConversationEntry>()
            .AsNoTracking()
            .Where(
                message =>
                    message.MemoryAggregateId == memoryAggregateId.Value
            )
            .OrderBy(message => message.Timestamp)
            .ThenBy(message => message.PromptId)
            .ThenBy(message => message.HookIndex)
            .ToListAsync(cancellationToken);

        return entries.Select(ToReadModel).ToList();
    }

    public async Task<MemoryConversationTextPage> GetText(
        AggregateId memoryAggregateId,
        int offset,
        int limit,
        CancellationToken cancellationToken = default
    )
    {
        var query = dbContext.Set<MemoryConversationEntry>()
            .AsNoTracking()
            .Where(
                message =>
                    message.MemoryAggregateId == memoryAggregateId.Value
                    && message.Message != string.Empty
            );
        var totalCount = await query.CountAsync(cancellationToken);
        var messages = await query
            .OrderBy(message => message.Timestamp)
            .ThenBy(message => message.PromptId)
            .ThenBy(message => message.HookIndex)
            .Skip(offset)
            .Take(limit)
            .Select(
                message => new MemoryConversationText(
                    new PromptId(message.PromptId),
                    message.HookIndex,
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
            .ToListAsync(cancellationToken);

        return new MemoryConversationTextPage(messages, totalCount);
    }

    public async Task<List<MemoryConversationCommentary>> GetCommentaries(
        AggregateId memoryAggregateId,
        CancellationToken cancellationToken
    )
    {
        var entries = await dbContext.Set<MemoryConversationCommentaryEntry>()
            .AsNoTracking()
            .Where(
                commentary =>
                    commentary.MemoryAggregateId == memoryAggregateId.Value
            )
            .OrderBy(commentary => commentary.Timestamp)
            .ThenBy(commentary => commentary.ItemId)
            .ToListAsync(cancellationToken);

        return entries
            .Select(
                commentary => new MemoryConversationCommentary(
                    AggregateId.FromDatabaseGuid(commentary.MemoryAggregateId),
                    new PromptId(commentary.PromptId),
                    commentary.ItemId,
                    commentary.Timestamp,
                    commentary.Text
                )
            )
            .ToList();
    }

    public async Task Write(
        IReadOnlyCollection<AggregateId> memoryAggregateIds,
        IReadOnlyCollection<MemoryConversationMessage> messages,
        IReadOnlyCollection<MemoryConversationCommentary> commentaries,
        CancellationToken cancellationToken = default
    )
    {
        var aggregateIds = memoryAggregateIds
            .Select(aggregateId => aggregateId.Value)
            .Distinct()
            .ToList();

        if (aggregateIds.Count == 0)
            return;

        await using var transaction = dbContext.Database.CurrentTransaction is null
            ? await dbContext.Database.BeginTransactionAsync(cancellationToken)
            : null;

        await dbContext.Set<MemoryConversationEntry>()
            .Where(
                message =>
                    aggregateIds.Contains(message.MemoryAggregateId)
            )
            .ExecuteDeleteAsync(cancellationToken);
        await dbContext.Set<MemoryConversationCommentaryEntry>()
            .Where(
                commentary =>
                    aggregateIds.Contains(commentary.MemoryAggregateId)
            )
            .ExecuteDeleteAsync(cancellationToken);

        await dbContext.Set<MemoryConversationEntry>().AddRangeAsync(
            messages.Select(ToEntry),
            cancellationToken
        );
        await dbContext.Set<MemoryConversationCommentaryEntry>().AddRangeAsync(
            commentaries.Select(
                commentary => new MemoryConversationCommentaryEntry
                {
                    MemoryAggregateId = commentary.MemoryAggregateId.Value,
                    PromptId = commentary.PromptId.Value,
                    ItemId = commentary.ItemId,
                    Timestamp = commentary.Timestamp,
                    Text = commentary.Text
                }
            ),
            cancellationToken
        );
        await dbContext.SaveChangesAsync(cancellationToken);

        if (transaction is not null)
            await transaction.CommitAsync(cancellationToken);
    }

    private static MemoryConversationEntry ToEntry(
        MemoryConversationMessage message
    ) =>
        new()
        {
            MemoryAggregateId = message.MemoryAggregateId.Value,
            PromptId = message.PromptId.Value,
            HookIndex = message.HookIndex,
            ThreadId = message.ThreadId.Value,
            Timestamp = message.Timestamp,
            HookEventName = message.HookEventName,
            Role = message.Role,
            Message = message.Message,
            PayloadJson = message.PayloadJson,
            InputTokens = message.InputTokens,
            CachedInputTokens = message.CachedInputTokens,
            CacheWriteInputTokens = message.CacheWriteInputTokens,
            OutputTokens = message.OutputTokens,
            ReasoningOutputTokens = message.ReasoningOutputTokens
        };

    private static MemoryConversationMessage ToReadModel(
        MemoryConversationEntry message
    ) =>
        new(
            AggregateId.FromDatabaseGuid(message.MemoryAggregateId),
            new ThreadId(message.ThreadId),
            new PromptId(message.PromptId),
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
}
