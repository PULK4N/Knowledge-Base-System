using System.Text.Json;
using ActionModule.Shared.Models;
using EventSourcing.Core;
using EventSourcing.Core.Interfaces;
using EventSourcing.Core.Providers;
using EventSourcing.Persistence.Interfaces;
using EventSourcing.Shared.Models;
using MemoryModule.Application.DTOs;
using MemoryModule.Application.Queries;
using MemoryModule.Domain;
using MemoryModule.Domain.Events;
using MemoryModule.Domain.Models;
using MemoryModule.Persistence.Interfaces;
using Microsoft.Extensions.Caching.Memory;
using Shared.Interfaces;
using StateMachineIds = SharedModule.Constants.StateMachineIds;

namespace MemoryModule.Application.Tests;

public sealed class MemoryQueryTests
{
    private static readonly Executor Executor =
        new()
        {
            Id = EventExecutor.FromDatabaseGuid(
                Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa")
            )
        };

    [Fact]
    public async Task Search_returns_memory_summaries_and_pagination_metadata()
    {
        var memoryId = AggregateId.FromDatabaseGuid(
            Guid.Parse("11111111-1111-1111-1111-111111111111")
        );
        var threadId = new ThreadId(
            Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa")
        );
        var repository = new FakeMemorySummaryRepository(
            new MemorySummarySearchResult(
                [
                    new MemorySummary(
                        memoryId,
                        threadId,
                        "Session title",
                        "Session summary",
                        3,
                        DateTime.UnixEpoch,
                        DateTime.UnixEpoch.AddMinutes(2),
                        DateTime.UnixEpoch.AddMinutes(3),
                        DateTime.UnixEpoch.AddMinutes(3),
                        ["claude-opus-5-5"]
                    )
                ],
                6
            )
        );
        var query = new SearchMemoriesQuery(repository)
        {
            Page = 2,
            PageSize = 5,
            Search = "session",
            HasSummary = true,
            MinimumPromptCount = 2,
            Model = " claude-opus-5-5 ",
            SortBy = MemorySummarySortField.PromptCount,
            SortDirection = SortDirection.Ascending
        };

        var result = await query.Execute(Executor);

        Assert.Equal(2, result.Page);
        Assert.Equal(5, result.PageSize);
        Assert.Equal(6, result.TotalCount);
        var item = Assert.Single(result.Items);
        Assert.Equal(memoryId.Value, item.MemoryId);
        Assert.Equal("Session title", item.SessionTitle);
        Assert.Equal(["claude-opus-5-5"], item.Models);
        var request = Assert.IsType<
            EntityQuery<MemorySummaryFilters, MemorySummarySortField>
        >(repository.LastSearchRequest);
        Assert.Equal(new PageRequest(2, 5), request.Page);
        Assert.Equal("session", request.Search);
        Assert.Equal(
            new MemorySummaryFilters(true, 2, Model: "claude-opus-5-5"),
            request.Filters
        );
        Assert.Equal(MemorySummarySortField.PromptCount, request.Sort.Field);
        Assert.Equal(SortDirection.Ascending, request.Sort.Direction);
    }

    [Theory]
    [InlineData(null, null, true)]
    [InlineData("2026-10-16T08:00:00", null, true)]
    [InlineData(null, "2026-10-16T18:00:00", true)]
    [InlineData("2026-10-16T08:00:00", "2026-10-16T18:00:00", true)]
    [InlineData("2026-10-16T18:00:00", "2026-10-16T08:00:00", false)]
    public async Task Search_passes_the_activity_range_as_utc(
        string? from,
        string? to,
        bool canExecute
    )
    {
        var repository = new FakeMemorySummaryRepository(
            new MemorySummarySearchResult([], 0)
        );
        var query = new SearchMemoriesQuery(repository)
        {
            ActiveFrom = from is null ? null : DateTime.Parse(from),
            ActiveTo = to is null ? null : DateTime.Parse(to)
        };

        Assert.Equal(canExecute, await query.CanExecute(Executor));
        if (!canExecute)
            return;

        await query.Execute(Executor);

        var filters = Assert.IsType<
            EntityQuery<MemorySummaryFilters, MemorySummarySortField>
        >(repository.LastSearchRequest).Filters;
        Assert.Equal(
            from is null ? null : DateTime.Parse(from),
            filters.ActiveFrom
        );
        Assert.Equal(
            to is null ? null : DateTime.Parse(to),
            filters.ActiveTo
        );
        Assert.All(
            new[] { filters.ActiveFrom, filters.ActiveTo }.OfType<DateTime>(),
            value => Assert.Equal(DateTimeKind.Utc, value.Kind)
        );
    }

    [Fact]
    public async Task Hybrid_search_returns_ranked_sessions_as_paged_summaries()
    {
        var first = CreateMemory(
            "11111111-1111-1111-1111-111111111111",
            "aaaaaaaa-1111-1111-1111-111111111111",
            "First summary",
            2
        );
        var second = CreateMemory(
            "22222222-2222-2222-2222-222222222222",
            "aaaaaaaa-2222-2222-2222-222222222222",
            "Second summary",
            3
        );
        var search = new FakeMemorySearch(
        [
            CreateSearchResult(second, matchedSummary: false, "match")
                with { Score = 0.9 },
            CreateSearchResult(second, matchedSummary: true, "summary")
                with { Score = 0.8 },
            CreateSearchResult(first, matchedSummary: true, "summary")
                with { Score = 0.7 }
        ]);
        var repository = new FakeMemorySummaryRepository(
            new MemorySummarySearchResult(
                [
                    CreateSummary(first, "First summary", 2),
                    CreateSummary(second, "Second summary", 3)
                ],
                2
            )
        );
        var query = new HybridSearchMemoriesQuery(search, repository)
        {
            Search = "model search",
            Page = 1,
            PageSize = 5
        };

        var result = await query.Execute(Executor);

        Assert.Equal(2, result.TotalCount);
        Assert.Equal(second.AggregateId.Value, result.Items[0].MemoryId);
        Assert.Equal(first.AggregateId.Value, result.Items[1].MemoryId);
        Assert.Equal(100, search.LastOptions!.ResultCount);
        Assert.Equal(100, search.LastOptions.CandidateCount);
        Assert.Equal(
            [second.AggregateId, first.AggregateId],
            repository.LastGetManyRequest
        );
    }

    [Fact]
    public async Task Hybrid_search_adds_sessions_found_only_by_the_source_pass()
    {
        var crowding = CreateMemory(
            "11111111-1111-1111-1111-111111111111",
            "aaaaaaaa-1111-1111-1111-111111111111",
            "Crowding summary",
            2
        );
        var crowdedOut = CreateMemory(
            "22222222-2222-2222-2222-222222222222",
            "aaaaaaaa-2222-2222-2222-222222222222",
            "Crowded out summary",
            3
        );
        // The ranked window holds only chunks of one session; the
        // session-grouped pass supplies the session it crowded out.
        var search = new FakeMemorySearch(
            [
                CreateSearchResult(crowding, matchedSummary: false, "match")
                    with { Score = 0.9 },
                CreateSearchResult(crowding, matchedSummary: true, "summary")
                    with { Score = 0.8 }
            ],
            [
                CreateSearchResult(crowding, matchedSummary: false, "match")
                    with { Score = 0.9 },
                CreateSearchResult(
                    crowdedOut,
                    matchedSummary: true,
                    "summary"
                ) with { Score = 0.4 }
            ]
        );
        var repository = new FakeMemorySummaryRepository(
            new MemorySummarySearchResult(
                [
                    CreateSummary(crowding, "Crowding summary", 2),
                    CreateSummary(crowdedOut, "Crowded out summary", 3)
                ],
                2
            )
        );
        var query = new HybridSearchMemoriesQuery(search, repository)
        {
            Search = "model search",
            Page = 1,
            PageSize = 5
        };

        var result = await query.Execute(Executor);

        Assert.Equal(2, result.TotalCount);
        Assert.Equal(crowding.AggregateId.Value, result.Items[0].MemoryId);
        Assert.Equal(crowdedOut.AggregateId.Value, result.Items[1].MemoryId);
        Assert.Equal(50, search.LastOptions!.SourceResultCount);
    }

    [Theory]
    [InlineData(null, new string[0], false)]
    [InlineData(" ", new string[0], false)]
    [InlineData("replay decision", new string[0], true)]
    [InlineData(null, new[] { "replay" }, true)]
    [InlineData("replay decision", new[] { "replay", "outbox" }, true)]
    [InlineData(null, new[] { " " }, false)]
    public async Task Hybrid_search_uses_the_query_and_keywords_it_is_given(
        string? search,
        string[] keywords,
        bool canExecute
    )
    {
        var memorySearch = new FakeMemorySearch([]);
        var query = new HybridSearchMemoriesQuery(
            memorySearch,
            new FakeMemorySummaryRepository(new MemorySummarySearchResult([], 0))
        )
        {
            Search = search,
            Keywords = keywords.ToList(),
            Model = "gpt-5.5-codex"
        };

        Assert.Equal(canExecute, await query.CanExecute(Executor));
        if (!canExecute)
            return;

        await query.Execute(Executor);

        Assert.Equal(search, memorySearch.LastQuery);
        Assert.Equal(keywords, memorySearch.LastKeywords);
        Assert.Equal("gpt-5.5-codex", memorySearch.LastOptions?.Model);
    }

    [Fact]
    public async Task Models_are_read_once_and_then_served_from_the_cache()
    {
        var repository = new FakeMemorySummaryRepository(
            new MemorySummarySearchResult([], 0),
            ["claude-opus-5-5", "gpt-5.5-codex"]
        );
        using var cache = new MemoryCache(new MemoryCacheOptions());

        var first = await new GetMemoryModelsQuery(repository, cache)
            .Execute(Executor);
        var second = await new GetMemoryModelsQuery(repository, cache)
            .Execute(Executor);

        Assert.Equal(["claude-opus-5-5", "gpt-5.5-codex"], first);
        Assert.Equal(first, second);
        Assert.Equal(1, repository.GetModelsCallCount);
    }

    [Fact]
    public async Task Hybrid_search_applies_summary_prompt_and_sort_filters()
    {
        var first = CreateMemory(
            "11111111-1111-1111-1111-111111111111",
            "aaaaaaaa-1111-1111-1111-111111111111",
            "First summary",
            2
        );
        var second = CreateMemory(
            "22222222-2222-2222-2222-222222222222",
            "aaaaaaaa-2222-2222-2222-222222222222",
            "Second summary",
            4
        );
        var withoutSummary = CreateMemory(
            "33333333-3333-3333-3333-333333333333",
            "aaaaaaaa-3333-3333-3333-333333333333",
            string.Empty,
            8
        );
        var search = new FakeMemorySearch(
        [
            CreateSearchResult(second, matchedSummary: true, "summary"),
            CreateSearchResult(withoutSummary, matchedSummary: false, "match"),
            CreateSearchResult(first, matchedSummary: true, "summary")
        ]);
        var repository = new FakeMemorySummaryRepository(
            new MemorySummarySearchResult(
                [
                    CreateSummary(first, "First summary", 2),
                    CreateSummary(second, "Second summary", 4),
                    CreateSummary(withoutSummary, string.Empty, 8)
                ],
                3
            )
        );
        var query = new HybridSearchMemoriesQuery(search, repository)
        {
            Search = "summary decisions",
            HasSummary = true,
            MinimumPromptCount = 2,
            SortBy = MemorySummarySortField.PromptCount,
            SortDirection = SortDirection.Ascending
        };

        var result = await query.Execute(Executor);

        Assert.Equal(2, result.TotalCount);
        Assert.Equal(
            [first.AggregateId.Value, second.AggregateId.Value],
            result.Items.Select(item => item.MemoryId)
        );
    }

    [Theory]
    [InlineData(null, null, true)]
    [InlineData("2026-10-16T08:00:00", null, true)]
    [InlineData(null, "2026-10-16T18:00:00", true)]
    [InlineData("2026-10-16T08:00:00", "2026-10-16T18:00:00", true)]
    [InlineData("2026-10-16T18:00:00", "2026-10-16T08:00:00", false)]
    public async Task Memory_search_passes_the_time_range_as_utc(
        string? from,
        string? to,
        bool canExecute
    )
    {
        var search = new FakeMemorySearch([]);
        var query = new SearchMemoryQuery(
            CreateStateCalculator(),
            new FakeEventStore(),
            search
        )
        {
            SearchText = "event sourcing decision",
            Keywords = ["event"],
            From = from is null ? null : DateTime.Parse(from),
            To = to is null ? null : DateTime.Parse(to),
            Model = "claude-opus-5-5"
        };

        Assert.Equal(canExecute, await query.CanExecute(Executor));
        if (!canExecute)
            return;

        await query.Execute(Executor);

        Assert.Equal("claude-opus-5-5", search.LastOptions?.Model);
        var timeRange = search.LastOptions?.TimeRange;
        Assert.NotNull(timeRange);
        Assert.Equal(
            from is null ? null : DateTime.Parse(from),
            timeRange.From
        );
        Assert.Equal(to is null ? null : DateTime.Parse(to), timeRange.To);
        Assert.All(
            new[] { timeRange.From, timeRange.To }.OfType<DateTime>(),
            value => Assert.Equal(DateTimeKind.Utc, value.Kind)
        );
    }

    // Both sessions start at the epoch; the first is last active at minute 3
    // and the second at minute 5.
    [Theory]
    [InlineData(null, null, 2)]
    [InlineData(4, null, 1)]
    [InlineData(6, null, 0)]
    [InlineData(null, -1, 0)]
    [InlineData(1, 2, 2)]
    public async Task Hybrid_search_keeps_sessions_active_in_the_range(
        int? fromMinute,
        int? toMinute,
        int expectedCount
    )
    {
        var first = CreateMemory(
            "11111111-1111-1111-1111-111111111111",
            "aaaaaaaa-1111-1111-1111-111111111111",
            "First summary",
            2
        );
        var second = CreateMemory(
            "22222222-2222-2222-2222-222222222222",
            "aaaaaaaa-2222-2222-2222-222222222222",
            "Second summary",
            4
        );
        var search = new FakeMemorySearch(
        [
            CreateSearchResult(second, matchedSummary: true, "summary"),
            CreateSearchResult(first, matchedSummary: true, "summary")
        ]);
        var repository = new FakeMemorySummaryRepository(
            new MemorySummarySearchResult(
                [
                    CreateSummary(first, "First summary", 2),
                    CreateSummary(second, "Second summary", 4)
                ],
                2
            )
        );
        var query = new HybridSearchMemoriesQuery(search, repository)
        {
            Search = "summary decisions",
            ActiveFrom = fromMinute is null
                ? null
                : DateTime.UnixEpoch.AddMinutes(fromMinute.Value),
            ActiveTo = toMinute is null
                ? null
                : DateTime.UnixEpoch.AddMinutes(toMinute.Value)
        };

        var result = await query.Execute(Executor);

        Assert.Equal(expectedCount, result.TotalCount);
    }

    [Fact]
    public async Task Search_returns_two_distinct_sessions_from_one_search()
    {
        var first = CreateMemory(
            "11111111-1111-1111-1111-111111111111",
            "aaaaaaaa-1111-1111-1111-111111111111",
            "User chose PostgreSQL vector memory search with bounded context retrieval",
            1
        );
        var duplicateFork = CreateMemory(
            "22222222-2222-2222-2222-222222222222",
            "aaaaaaaa-2222-2222-2222-222222222222",
            "User chose PostgreSQL vector memory search with bounded context retrieval today",
            1
        );
        var second = CreateMemory(
            "33333333-3333-3333-3333-333333333333",
            "aaaaaaaa-3333-3333-3333-333333333333",
            "Different session summary",
            1
        );
        var search = new FakeMemorySearch(
        [
            CreateSearchResult(first, matchedSummary: true, "summary"),
            CreateSearchResult(duplicateFork, matchedSummary: true, "duplicate"),
            CreateSearchResult(second, matchedSummary: false, "matched prompt text")
        ]);
        var query = new SearchMemoryQuery(
            CreateStateCalculator(),
            new FakeEventStore(first, duplicateFork, second),
            search
        )
        {
            SearchText = "event sourcing decision",
            Keywords = ["event", "sourcing"]
        };

        var result = await query.Execute(Executor);

        Assert.Equal(1, search.CallCount);
        Assert.Equal(20, search.LastOptions!.ResultCount);
        Assert.Equal(2, result.Results.Count);
        Assert.Equal(first.AggregateId.Value, result.Results[0].MemoryId);
        Assert.True(result.Results[0].MatchedSummary);
        Assert.Null(result.Results[0].PromptId);
        Assert.Null(result.Results[0].MatchedText);
        Assert.Equal(second.AggregateId.Value, result.Results[1].MemoryId);
        Assert.False(result.Results[1].MatchedSummary);
        Assert.Equal(second.PromptIds[0].Value, result.Results[1].PromptId);
        Assert.Equal("Different session summary", result.Results[1].Summary);
        Assert.Equal("matched prompt text", result.Results[1].MatchedText);
    }

    [Fact]
    public async Task Search_truncates_summary_and_text_to_the_requested_budget()
    {
        var memory = CreateMemory(
            "11111111-1111-1111-1111-111111111111",
            "aaaaaaaa-1111-1111-1111-111111111111",
            new string('s', 1000),
            1
        );
        var search = new FakeMemorySearch(
        [
            CreateSearchResult(
                memory,
                matchedSummary: false,
                new string('m', 1000)
            )
        ]);
        var query = new SearchMemoryQuery(
            CreateStateCalculator(),
            new FakeEventStore(memory),
            search
        )
        {
            SearchText = "long memory",
            Keywords = ["memory"],
            MaxTokens = SearchMemoryQuery.MinimumMaximumTokens
        };

        var result = await query.Execute(Executor);

        Assert.True(result.IsTruncated);
        Assert.InRange(
            result.ApproximateTokenCount,
            1,
            query.MaxTokens
        );
        Assert.NotEmpty(Assert.Single(result.Results).Summary);
        Assert.Null(Assert.Single(result.Results).MatchedText);
    }

    [Fact]
    public async Task PromptWindow_returns_requested_neighbours_around_anchor()
    {
        var memory = CreateMemory(
            "11111111-1111-1111-1111-111111111111",
            "aaaaaaaa-1111-1111-1111-111111111111",
            "Summary",
            5
        );
        var query = new GetMemoryPromptWindowQuery(
            CreateStateCalculator(),
            new FakeEventStore(memory)
        )
        {
            MemoryId = memory.AggregateId.Value,
            PromptId = memory.PromptIds[2].Value,
            Before = 1,
            After = 1
        };

        var result = await query.Execute(Executor);

        var window = Assert.IsType<MemoryPromptWindowResult>(result);
        Assert.Equal(memory.PromptIds[2].Value, window.AnchorPromptId);
        Assert.Equal(
            memory.PromptIds.Skip(1).Take(3).Select(id => id.Value),
            window.Prompts.Select(prompt => prompt.PromptId)
        );
        Assert.True(window.HasMoreBefore);
        Assert.True(window.HasMoreAfter);
        Assert.All(
            window.Prompts,
            prompt => Assert.Contains("prompt-", prompt.Text)
        );
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task PromptWindow_returns_commentaries_apart_from_the_prompt_text_only_when_asked(
        bool includeProgressComments
    )
    {
        var memory = CreateMemory(
            "11111111-1111-1111-1111-111111111111",
            "aaaaaaaa-1111-1111-1111-111111111111",
            "Summary",
            1
        );
        memory.Events.Add(
            CreatePayload(
                memory.AggregateId,
                memory.Events.Count + 1,
                new CodexCommentaryRecordedV1(memory.ThreadId, memory.PromptIds[0], "item-2", "Checking the log")
            )
        );
        var query = new GetMemoryPromptWindowQuery(
            CreateStateCalculator(),
            new FakeEventStore(memory)
        )
        {
            MemoryId = memory.AggregateId.Value,
            IncludeProgressComments = includeProgressComments
        };

        var result = await query.Execute(Executor);

        var prompt = Assert.Single(Assert.IsType<MemoryPromptWindowResult>(result).Prompts);
        Assert.Contains("prompt-1", prompt.Text);
        Assert.DoesNotContain("Checking the log", prompt.Text);
        Assert.Equal(
            includeProgressComments ? ["Checking the log"] : [],
            prompt.Commentaries.Select(commentary => commentary.Text).ToList()
        );
    }

    private static MemoryFixture CreateMemory(
        string aggregateId,
        string threadId,
        string summary,
        int promptCount
    )
    {
        var id = AggregateId.FromDatabaseGuid(Guid.Parse(aggregateId));
        var thread = new ThreadId(Guid.Parse(threadId));
        var promptIds = Enumerable.Range(1, promptCount)
            .Select(
                index => new PromptId(
                    Guid.Parse($"bbbbbbbb-bbbb-bbbb-bbbb-{index:D12}")
                )
            )
            .ToList();
        var events = promptIds
            .Select(
                (promptId, index) => CreatePayload(
                    id,
                    index + 1,
                    new CodexPromptHookRecordedV1(
                        thread,
                        promptId,
                        "after_agent",
                        JsonSerializer.SerializeToElement(
                            new { message = $"prompt-{index + 1}" }
                        )
                    )
                )
            )
            .ToList();
        events.Add(
            CreatePayload(
                id,
                promptCount + 1,
                new ChatSummaryAddedV1(summary)
            )
        );

        return new MemoryFixture(id, thread, promptIds, events);
    }

    private static EventPayload CreatePayload(
        AggregateId aggregateId,
        int orderNumber,
        EventSourcing.Shared.Interfaces.IEvent eventData
    ) =>
        new()
        {
            EventExecutionInfo = new EventExecutionInfo
            {
                AggregateId = aggregateId,
                EventExecutor = Executor.Id,
                EventName = eventData.GetType().Name,
                StateMachineId = StateMachineIds.Memory,
                OrderNumber = (uint)orderNumber,
                Timestamp = DateTime.UnixEpoch.AddMinutes(orderNumber)
            },
            EventData = eventData
        };

    private static MemorySearchResult CreateSearchResult(
        MemoryFixture memory,
        bool matchedSummary,
        string text
    ) =>
        new(
            new MemorySearchCandidate(
                memory.AggregateId,
                memory.ThreadId,
                matchedSummary ? default : memory.PromptIds[0],
                0,
                0,
                DateTime.UnixEpoch,
                matchedSummary
                    ? MemorySearchDocumentSources.ChatSummary
                    : "after_agent",
                null,
                text
            ),
            1,
            1,
            1
        );

    private static MemorySummary CreateSummary(
        MemoryFixture memory,
        string summary,
        int promptCount
    ) =>
        new(
            memory.AggregateId,
            memory.ThreadId,
            string.Empty,
            summary,
            promptCount,
            DateTime.UnixEpoch,
            DateTime.UnixEpoch.AddMinutes(promptCount),
            DateTime.UnixEpoch.AddMinutes(promptCount + 1),
            DateTime.UnixEpoch.AddMinutes(promptCount + 1),
            []
        );

    private static StateCalculator CreateStateCalculator() =>
        new(
            new OrderNumberHelper(),
            new MemoryStateDataProvider(),
            new EmptyEventValidatorProvider(),
            new TestStateMachineDefinitionProvider()
        );

    private sealed record MemoryFixture(
        AggregateId AggregateId,
        ThreadId ThreadId,
        List<PromptId> PromptIds,
        List<EventPayload> Events
    );

    private sealed class FakeMemorySearch(
        IReadOnlyList<MemorySearchResult> results,
        IReadOnlyList<MemorySearchResult>? sourceResults = null
    ) : IMemorySearch
    {
        public int CallCount { get; private set; }
        public HybridMemorySearchOptions? LastOptions { get; private set; }
        public string? LastQuery { get; private set; }
        public List<string>? LastKeywords { get; private set; }

        public Task<IReadOnlyList<MemorySearchResult>> Search(
            string? query,
            List<string> keywords,
            HybridMemorySearchOptions? options = null,
            CancellationToken cancellationToken = default
        )
        {
            CallCount++;
            LastOptions = options;
            return Task.FromResult(results);
        }

        public Task<MemorySearchResults> SearchWithSources(
            string? query,
            List<string> keywords,
            HybridMemorySearchOptions? options = null,
            CancellationToken cancellationToken = default
        )
        {
            CallCount++;
            LastOptions = options;
            LastQuery = query;
            LastKeywords = keywords;
            return Task.FromResult(
                new MemorySearchResults(results, sourceResults ?? [])
            );
        }
    }

    private sealed class FakeMemorySummaryRepository(
        MemorySummarySearchResult result,
        List<string>? models = null
    ) : IMemorySummaryRepository
    {
        public object? LastSearchRequest { get; private set; }
        public int GetModelsCallCount { get; private set; }
        public IReadOnlyCollection<AggregateId>? LastGetManyRequest { get; private set; }

        public Task<MemorySummary?> Get(
            AggregateId memoryAggregateId,
            CancellationToken cancellationToken = default
        ) => Task.FromResult(
            result.Items.FirstOrDefault(
                summary =>
                    summary.MemoryAggregateId == memoryAggregateId
            )
        );

        public Task<List<MemorySummary>> GetMany(
            IReadOnlyCollection<AggregateId> memoryAggregateIds,
            CancellationToken cancellationToken = default
        )
        {
            LastGetManyRequest = memoryAggregateIds;
            return Task.FromResult(
                result.Items
                    .Where(summary => memoryAggregateIds.Contains(
                        summary.MemoryAggregateId
                    ))
                    .ToList()
            );
        }

        public Task<List<string>> GetModels(
            CancellationToken cancellationToken = default
        )
        {
            GetModelsCallCount++;
            return Task.FromResult((models ?? []).ToList());
        }

        public Task<MemorySummarySearchResult> Search(
            EntityQuery<MemorySummaryFilters, MemorySummarySortField> request,
            CancellationToken cancellationToken = default
        )
        {
            LastSearchRequest = request;
            return Task.FromResult(result);
        }

        public Task Write(
            IReadOnlyCollection<AggregateId> memoryAggregateIds,
            IReadOnlyCollection<MemorySummary> summaries,
            CancellationToken cancellationToken = default
        ) => throw new NotSupportedException();
    }

    private sealed class FakeEventStore(
        params MemoryFixture[] memories
    ) : IEventStore
    {
        private readonly Dictionary<AggregateId, List<EventPayload>> _events =
            memories.ToDictionary(
                memory => memory.AggregateId,
                memory => memory.Events
            );

        public Task<Dictionary<AggregateId, List<EventPayload>>> GetEvents(
            List<AggregateId> aggregateIds
        ) =>
            Task.FromResult(
                aggregateIds.ToDictionary(
                    aggregateId => aggregateId,
                    aggregateId => _events.TryGetValue(
                        aggregateId,
                        out var events
                    )
                        ? events.ToList()
                        : []
                )
            );

        public Task Write(List<StateInfo> stateInfos) =>
            throw new NotSupportedException();
    }

    private sealed class MemoryStateDataProvider : IStateDataProvider
    {
        public object GetStateDataByStateMachine(
            string stateMachineId,
            AggregateId aggregateId
        ) => new MemoryStateData(aggregateId);
    }

    private sealed class EmptyEventValidatorProvider
        : IEventValidatorProvider
    {
        public List<IPreEventValidator> GetPreEventStateValidators(
            EventPayload payload
        ) => new List<IPreEventValidator>();

        public List<IPostEventValidator> GetPostEventStateValidators(
            EventPayload payload
        ) => new List<IPostEventValidator>();
    }
}
