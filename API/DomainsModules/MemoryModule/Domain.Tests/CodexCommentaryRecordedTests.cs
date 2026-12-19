using EventSourcing.Shared.Models;
using MemoryModule.Domain.Events;
using MemoryModule.Domain.Models;
using MemoryModule.Domain.Validators;

namespace MemoryModule.Domain.Tests;

public sealed class CodexCommentaryRecordedTests
{
    private static readonly ThreadId ThreadId =
        new(Guid.Parse("019fb72e-e0c3-7452-b32b-5bbf65433c98"));

    private static readonly PromptId PromptId =
        new(Guid.Parse("019fb72e-e3c3-7093-a89d-050d309ca4ac"));

    private static readonly DateTime Timestamp =
        new(2026, 12, 19, 9, 30, 0, DateTimeKind.Utc);

    private static readonly AggregateId MemoryAggregateId =
        AggregateId.FromDatabaseGuid(
            Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa")
        );

    [Fact]
    public void Apply_FirstRecord_SetsThreadAndCreatesPromptWithCommentary()
    {
        var state = new MemoryStateData(MemoryAggregateId);

        var result = new CodexCommentaryRecordedV1(
            ThreadId, PromptId, "item-2", "I'll check the build log first."
        ).Apply(state, ExecutionInfo(Timestamp));

        Assert.Same(state, result);
        Assert.Equal(ThreadId, state.ThreadId);
        var prompt = Assert.Single(state.ChatPrompts).Value;
        Assert.Equal(Timestamp, prompt.PromptStartTimestamp);
        var commentary = Assert.Single(prompt.Commentaries);
        Assert.Equal("item-2", commentary.ItemId);
        Assert.Equal("I'll check the build log first.", commentary.Text);
        Assert.Equal(Timestamp, commentary.Timestamp);
        Assert.Empty(prompt.PromptHookRecords);
        Assert.Empty(prompt.ToolCalls);
    }

    [Fact]
    public void Apply_ExistingPrompt_AppendsInOrderWithoutChangingPromptStart()
    {
        var promptStart = Timestamp.AddMinutes(-1);
        var state = new MemoryStateData(MemoryAggregateId)
        {
            ThreadId = ThreadId,
            ChatPrompts =
            {
                [PromptId] = new ChatPrompt
                {
                    PromptId = PromptId,
                    PromptStartTimestamp = promptStart
                }
            }
        };

        new CodexCommentaryRecordedV1(ThreadId, PromptId, "item-2", "First")
            .Apply(state, ExecutionInfo(Timestamp));
        new CodexCommentaryRecordedV1(ThreadId, PromptId, "item-5", "Second")
            .Apply(state, ExecutionInfo(Timestamp.AddSeconds(10)));

        var prompt = state.ChatPrompts[PromptId];
        Assert.Equal(promptStart, prompt.PromptStartTimestamp);
        Assert.Equal(
            ["item-2", "item-5"],
            prompt.Commentaries.Select(commentary => commentary.ItemId)
        );
    }

    [Theory]
    [InlineData(false, "item-2", true)]
    [InlineData(true, "item-5", true)]
    [InlineData(true, "item-2", false)]
    public void CommentaryMustNotBeRecorded_RejectsAnItemThePromptAlreadyHas(
        bool withPrompt,
        string itemId,
        bool expected
    )
    {
        var state = new MemoryStateData(MemoryAggregateId);
        if (withPrompt)
            new CodexCommentaryRecordedV1(ThreadId, PromptId, "item-2", "First")
                .Apply(state, ExecutionInfo(Timestamp));
        var payload = EventPayload.Create(
            EventExecutor.FromDatabaseGuid(
                Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb")
            ),
            MemoryAggregateId,
            "memory-state-machine",
            new CodexCommentaryRecordedV1(ThreadId, PromptId, itemId, "Again")
        );

        var result = new CommentaryMustNotBeRecordedValidator().Validate(state, payload);

        Assert.Equal(expected, result.Succeded);
        Assert.Equal(expected, result.FailureReason is null);
    }

    private static EventExecutionInfo ExecutionInfo(DateTime timestamp) =>
        new()
        {
            AggregateId = MemoryAggregateId,
            Timestamp = timestamp
        };
}
