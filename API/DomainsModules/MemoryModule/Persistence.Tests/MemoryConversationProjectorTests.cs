using System.Text.Json;
using EventSourcing.Shared.Models;
using MemoryModule.Domain;
using MemoryModule.Domain.Models;
using MemoryModule.Persistence.Interfaces;

namespace MemoryModule.Persistence.Tests;

public sealed class MemoryConversationProjectorTests
{
    private static readonly AggregateId MemoryId =
        AggregateId.FromDatabaseGuid(
            Guid.Parse("11111111-1111-1111-1111-111111111111")
        );
    private static readonly PromptId FirstPromptId =
        new(Guid.Parse("cccccccc-cccc-cccc-cccc-000000000001"));
    private static readonly PromptId SecondPromptId =
        new(Guid.Parse("cccccccc-cccc-cccc-cccc-000000000002"));

    [Fact]
    public async Task Update_writes_each_hook_as_an_ordered_conversation_turn()
    {
        var repository = new FakeMemoryConversationRepository();
        var projector = new MemoryConversationProjector(repository);

        await projector.Update([CreateStateInfo(CreateMemory())]);

        Assert.Equal([MemoryId], repository.AggregateIds);
        Assert.Equal(
            [
                (PromptHookMessageRoles.User, "Refactor the outbox"),
                (PromptHookMessageRoles.Assistant, "Refactored it."),
                (PromptHookMessageRoles.Hook, "")
            ],
            repository.Messages
                .Select(message => (message.Role, message.Message))
                .ToList()
        );
        Assert.Equal(
            [FirstPromptId, FirstPromptId, SecondPromptId],
            repository.Messages.Select(message => message.PromptId).ToList()
        );
        Assert.Equal(
            [0, 1, 0],
            repository.Messages.Select(message => message.HookIndex).ToList()
        );
        Assert.Equal(
            "UserPromptSubmit",
            repository.Messages[0].HookEventName
        );
        Assert.Equal(
            DateTime.UnixEpoch,
            repository.Messages[0].Timestamp
        );
    }

    [Fact]
    public async Task Update_carries_prompt_usage_on_hooks_and_preserves_unknown_counts()
    {
        var repository = new FakeMemoryConversationRepository();
        var memory = CreateMemory();
        var prompt = memory.ChatPrompts[FirstPromptId];
        prompt.InputTokens = 100;
        prompt.CachedInputTokens = 60;
        prompt.CacheWriteInputTokens = 20;
        prompt.OutputTokens = 15;
        prompt.ReasoningOutputTokens = 5;

        await new MemoryConversationProjector(repository).Update([CreateStateInfo(memory)]);

        Assert.All(repository.Messages.Where(message => message.PromptId == FirstPromptId), message =>
        {
            Assert.Equal(100L, message.InputTokens);
            Assert.Equal(60L, message.CachedInputTokens);
            Assert.Equal(20L, message.CacheWriteInputTokens);
            Assert.Equal(15L, message.OutputTokens);
            Assert.Equal(5L, message.ReasoningOutputTokens);
        });
        Assert.Null(repository.Messages.Single(message => message.PromptId == SecondPromptId).InputTokens);
    }

    [Fact]
    public async Task Update_keeps_the_whole_payload_for_expanding_a_turn()
    {
        var repository = new FakeMemoryConversationRepository();
        var projector = new MemoryConversationProjector(repository);

        await projector.Update([CreateStateInfo(CreateMemory())]);

        var prompt = repository.Messages[0];
        using var payload = JsonDocument.Parse(prompt.PayloadJson);
        Assert.Equal(
            "Refactor the outbox",
            payload.RootElement.GetProperty("prompt").GetString()
        );
        Assert.Equal(
            "019f",
            payload.RootElement.GetProperty("session_id").GetString()
        );
        Assert.Contains(
            "session_id",
            repository.Messages[2].PayloadJson
        );
    }

    [Fact]
    public async Task Update_removes_the_conversation_of_a_deleted_memory()
    {
        var repository = new FakeMemoryConversationRepository();
        var projector = new MemoryConversationProjector(repository);
        var memory = CreateMemory();
        memory.IsDeleted = true;

        await projector.Update([CreateStateInfo(memory)]);

        Assert.Equal([MemoryId], repository.AggregateIds);
        Assert.Empty(repository.Messages);
    }

    [Fact]
    public async Task Update_links_attachments_in_the_prompt_that_carried_them()
    {
        var repository = new FakeMemoryConversationRepository();
        var projector = new MemoryConversationProjector(repository);
        var memory = CreateMemory();
        var prompt = memory.ChatPrompts[FirstPromptId];
        prompt.PromptHookRecords[0] = CreateHook(
            "UserPromptSubmit",
            """{"session_id":"019f","prompt":"Compare [Image #1] with the old one"}"""
        );
        prompt.Attachments =
        [
            CreateAttachment("11111111-0000-0000-0000-000000000001", "image/png", "[Image #1]"),
            CreateAttachment("11111111-0000-0000-0000-000000000002", "image/png", "[Image #1]"),
            CreateAttachment("11111111-0000-0000-0000-000000000003", "application/pdf", null)
        ];

        await projector.Update([CreateStateInfo(memory)]);

        Assert.Equal(
            "Compare ![Image #1](/api/attachments/11111111-0000-0000-0000-000000000001) "
                + "with the old one\n\n"
                + "[spec.pdf](/api/attachments/11111111-0000-0000-0000-000000000003)",
            repository.Messages[0].Message
        );
        Assert.Equal("Refactored it.", repository.Messages[1].Message);
    }

    [Theory]
    [InlineData("")]
    [InlineData("Look at this")]
    public async Task Update_appends_images_without_placeholders_to_the_user_message(string text)
    {
        var repository = new FakeMemoryConversationRepository();
        var memory = CreateMemory();
        var prompt = memory.ChatPrompts[FirstPromptId];
        prompt.PromptHookRecords[0] = CreateHook(
            "UserPromptSubmit",
            JsonSerializer.Serialize(new { prompt = text })
        );
        prompt.Attachments =
        [CreateAttachment("11111111-0000-0000-0000-000000000001", "image/png", "[Image #1]")];

        await new MemoryConversationProjector(repository).Update([CreateStateInfo(memory)]);

        Assert.Equal(PromptHookMessageRoles.User, repository.Messages[0].Role);
        Assert.Equal(
            (text.Length > 0 ? text + "\n\n" : "")
                + "![Image #1](/api/attachments/11111111-0000-0000-0000-000000000001)",
            repository.Messages[0].Message
        );
        Assert.Equal("Refactored it.", repository.Messages[1].Message);
    }

    [Fact]
    public async Task Update_keeps_images_on_their_submission_when_user_messages_share_a_turn()
    {
        var repository = new FakeMemoryConversationRepository();
        var memory = CreateMemory();
        var prompt = memory.ChatPrompts[FirstPromptId];
        prompt.PromptHookRecords =
        [
            CreateHook("UserPromptSubmit", """{"prompt":"First"}"""),
            CreateHook("UserPromptSubmit", """{"prompt":"Second"}"""),
            CreateHook("UserPromptSubmit", """{"prompt":""}"""),
            CreateHook("Stop", """{"last_assistant_message":"Done"}""")
        ];
        prompt.Attachments =
        [
            CreateAttachment("11111111-0000-0000-0000-000000000001", "image/png", "[Image #1]")
                with { UserMessageIndex = 0 },
            CreateAttachment("11111111-0000-0000-0000-000000000002", "image/png", "[Image #1]")
                with { UserMessageIndex = 2 }
        ];

        await new MemoryConversationProjector(repository).Update([CreateStateInfo(memory)]);

        Assert.Equal("First\n\n![Image #1](/api/attachments/11111111-0000-0000-0000-000000000001)", repository.Messages[0].Message);
        Assert.Equal("Second", repository.Messages[1].Message);
        Assert.Equal("![Image #1](/api/attachments/11111111-0000-0000-0000-000000000002)", repository.Messages[2].Message);
        Assert.Equal(PromptHookMessageRoles.User, repository.Messages[2].Role);
        Assert.Equal("Done", repository.Messages[3].Message);
    }

    [Fact]
    public async Task Update_writes_commentaries_apart_from_the_messages()
    {
        var repository = new FakeMemoryConversationRepository();
        var memory = CreateMemory();
        memory.ChatPrompts[FirstPromptId].Commentaries =
        [
            new CommentaryRecord { ItemId = "item-2", Text = "Checking the log", Timestamp = DateTime.UnixEpoch.AddSeconds(1) },
            new CommentaryRecord { ItemId = "item-5", Text = "Fixing it", Timestamp = DateTime.UnixEpoch.AddSeconds(2) }
        ];

        await new MemoryConversationProjector(repository).Update([CreateStateInfo(memory)]);

        Assert.Equal(
            ["UserPromptSubmit", "Stop", "SessionStart"],
            repository.Messages.Select(message => message.HookEventName).ToList()
        );
        Assert.Equal(
            [
                new MemoryConversationCommentary(MemoryId, FirstPromptId, "item-2", DateTime.UnixEpoch.AddSeconds(1), "Checking the log"),
                new MemoryConversationCommentary(MemoryId, FirstPromptId, "item-5", DateTime.UnixEpoch.AddSeconds(2), "Fixing it")
            ],
            repository.Commentaries
        );
    }

    private static MemoryStateData CreateMemory()
    {
        var memory = new MemoryStateData(MemoryId)
        {
            ThreadId = new ThreadId(
                Guid.Parse("33333333-3333-3333-3333-333333333333")
            )
        };
        memory.ChatPrompts.Add(
            FirstPromptId,
            new ChatPrompt
            {
                PromptId = FirstPromptId,
                PromptStartTimestamp = DateTime.UnixEpoch,
                PromptHookRecords =
                [
                    CreateHook(
                        "UserPromptSubmit",
                        """{"session_id":"019f","prompt":"Refactor the outbox"}"""
                    ),
                    CreateHook(
                        "Stop",
                        """{"session_id":"019f","last_assistant_message":"Refactored it."}"""
                    )
                ]
            }
        );
        memory.ChatPrompts.Add(
            SecondPromptId,
            new ChatPrompt
            {
                PromptId = SecondPromptId,
                PromptStartTimestamp = DateTime.UnixEpoch.AddMinutes(2),
                PromptHookRecords =
                [
                    CreateHook(
                        "SessionStart",
                        """{"session_id":"019f","source":"compact"}"""
                    )
                ]
            }
        );

        return memory;
    }

    private static MemoryAttachment CreateAttachment(
        string id,
        string fileType,
        string? placeholder
    ) =>
        new()
        {
            Id = new AttachmentId(Guid.Parse(id)),
            Name = placeholder is null ? "spec.pdf" : "image-1.png",
            Size = 1,
            FileType = fileType,
            Extension = placeholder is null ? "pdf" : "png",
            Placeholder = placeholder
        };

    private static PromptHookRecord CreateHook(
        string hookEventName,
        string payloadJson
    ) =>
        new()
        {
            HookEventName = hookEventName,
            Payload = JsonDocument.Parse(payloadJson).RootElement.Clone()
        };

    private static StateInfo CreateStateInfo(MemoryStateData memory) =>
        StateInfo.Create(memory, "memory-state-machine", memory.Id);

    private sealed class FakeMemoryConversationRepository
        : IMemoryConversationRepository
    {
        public IReadOnlyList<AggregateId> AggregateIds { get; private set; } = [];
        public IReadOnlyList<MemoryConversationMessage> Messages
        {
            get;
            private set;
        } = [];
        public IReadOnlyList<MemoryConversationCommentary> Commentaries
        {
            get;
            private set;
        } = [];

        public Task<List<MemoryConversationCommentary>> GetCommentaries(
            AggregateId memoryAggregateId,
            CancellationToken cancellationToken
        ) => throw new NotSupportedException();

        public Task<List<MemoryConversationMessage>> Get(
            AggregateId memoryAggregateId,
            CancellationToken cancellationToken = default
        ) => throw new NotSupportedException();

        public Task<MemoryConversationTextPage> GetText(
            AggregateId memoryAggregateId,
            int offset,
            int limit,
            CancellationToken cancellationToken = default
        ) => throw new NotSupportedException();

        public Task Write(
            IReadOnlyCollection<AggregateId> memoryAggregateIds,
            IReadOnlyCollection<MemoryConversationMessage> messages,
            IReadOnlyCollection<MemoryConversationCommentary> commentaries,
            CancellationToken cancellationToken = default
        )
        {
            AggregateIds = memoryAggregateIds.ToList();
            Messages = messages.ToList();
            Commentaries = commentaries.ToList();
            return Task.CompletedTask;
        }
    }
}
