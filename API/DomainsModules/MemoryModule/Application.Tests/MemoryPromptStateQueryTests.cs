using System.Text.Json;
using ActionModule.Shared.Models;
using EventSourcing.Core;
using EventSourcing.Core.Providers;
using EventSourcing.Core.Interfaces;
using EventSourcing.Persistence.Interfaces;
using EventSourcing.Shared.Interfaces;
using EventSourcing.Shared.Models;
using MemoryModule.Application.Queries.Prompts;
using MemoryModule.Domain;
using MemoryModule.Domain.Events;
using MemoryModule.Domain.Models;
using ProjectModule.Shared;
using Shared.Interfaces;
using SharedModule.Constants;
using StateMachineIds = SharedModule.Constants.StateMachineIds;

namespace MemoryModule.Application.Tests;

[Collection(EventTypeRegistrationCollection.Name)]
public sealed class MemoryPromptStateQueryTests
{
    private static readonly Executor Executor =
        new()
        {
            Id = EventExecutor.FromDatabaseGuid(
                Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa")
            )
        };
    private static readonly AggregateId MemoryId =
        AggregateId.FromDatabaseGuid(Guid.Parse("22222222-2222-2222-2222-222222222222"));
    private static readonly ThreadId ThreadId =
        new(Guid.Parse("33333333-3333-3333-3333-333333333333"));
    private static readonly PromptId FirstPromptId =
        new(Guid.Parse("44444444-4444-4444-4444-000000000001"));
    private static readonly PromptId SecondPromptId =
        new(Guid.Parse("44444444-4444-4444-4444-000000000002"));
    private static readonly SandboxTarget Sandbox =
        new(
            new ProjectId(Guid.Parse("44444444-4444-4444-4444-444444444444")),
            "KB",
            new SandboxId(Guid.Parse("55555555-5555-5555-5555-555555555555")),
            Guid.Parse("66666666-6666-6666-6666-666666666666"),
            AgentCli.Codex,
            "/repos/kb"
        );
    private static readonly ISandboxTargets SandboxTargets = new StubSandboxTargets(Sandbox);
    private static readonly Guid ImageId =
        Guid.Parse("55555555-5555-5555-5555-555555555555");

    [Fact]
    public async Task Light_conversation_returns_prompt_text_and_counts()
    {
        var handler = await CreateHandler(
            new ClaudePromptHookRecordedV1(
                ThreadId,
                FirstPromptId,
                "UserPromptSubmit",
                Payload(new { prompt = "Look at [Image #1]", session_title = "Title" })
            ),
            new MemoryAttachmentAddedV1(FirstPromptId, Image("[Image #1]", null)),
            new ClaudeToolCallRecordedV1(ThreadId, FirstPromptId, "Read", "toolu_1", Payload(new { tool_input = "a" })),
            new ClaudePromptHookRecordedV1(ThreadId, FirstPromptId, "PreCompact", Payload(new { trigger = "auto" })),
            new ClaudePromptHookRecordedV1(
                ThreadId,
                FirstPromptId,
                "Stop",
                Payload(new { last_assistant_message = "Done" })
            ),
            new ClaudePromptHookRecordedV1(
                ThreadId,
                SecondPromptId,
                "UserPromptSubmit",
                Payload(new { prompt = "Next" })
            )
        );

        var result = await new GetMemoryLightConversationQuery(handler, SandboxTargets)
        {
            MemoryId = MemoryId.Value
        }.Execute(Executor);

        Assert.NotNull(result);
        Assert.Equal(MemoryId.Value, result.MemoryId);
        Assert.Equal(ThreadId.Value, result.ThreadId);
        Assert.Equal("Title", result.SessionTitle);
        Assert.Equal(
            [FirstPromptId.Value, SecondPromptId.Value],
            result.Prompts.Select(prompt => prompt.PromptId).ToList()
        );
        var first = result.Prompts[0];
        Assert.Equal(1, first.ToolCallCount);
        Assert.Equal(3, first.HookRecordCount);
        Assert.Equal(
            [
                (0, "UserPromptSubmit", PromptHookMessageRoles.User,
                    $"Look at ![Image #1]({AttachmentRoutes.Content(ImageId)})"),
                (1, "PreCompact", PromptHookMessageRoles.Hook, ""),
                (2, "Stop", PromptHookMessageRoles.Assistant, "Done")
            ],
            first.Messages
                .Select(message => (message.HookIndex, message.HookEventName, message.Role, message.Text))
                .ToList()
        );
    }

    [Fact]
    public async Task Light_conversation_lists_commentary_apart_from_the_hook_messages()
    {
        var handler = await CreateHandler(
            new CodexPromptHookRecordedV1(ThreadId, FirstPromptId, "UserPromptSubmit", Payload(new { prompt = "Build it" })),
            new CodexCommentaryRecordedV1(ThreadId, FirstPromptId, "item-2", "Checking the log"),
            new CodexToolCallRecordedV1(ThreadId, FirstPromptId, "Bash", "call-1", Payload(new { tool_input = "a" })),
            new CodexCommentaryRecordedV1(ThreadId, FirstPromptId, "item-5", "Fixing the using"),
            new CodexPromptHookRecordedV1(ThreadId, FirstPromptId, "Stop", Payload(new { last_assistant_message = "Done" }))
        );

        var result = await new GetMemoryLightConversationQuery(handler, SandboxTargets)
        {
            MemoryId = MemoryId.Value
        }.Execute(Executor);

        Assert.NotNull(result);
        var prompt = Assert.Single(result.Prompts);
        Assert.Equal(
            [(0, "UserPromptSubmit", "Build it"), (1, "Stop", "Done")],
            prompt.Messages.Select(message => (message.HookIndex, message.HookEventName, message.Text)).ToList()
        );
        Assert.Equal(
            [("item-2", "Checking the log"), ("item-5", "Fixing the using")],
            prompt.Commentaries.Select(commentary => (commentary.ItemId, commentary.Text)).ToList()
        );
    }

    [Fact]
    public async Task Light_conversation_places_codex_attachments_in_their_user_message()
    {
        var handler = await CreateHandler(
            new CodexPromptHookRecordedV1(ThreadId, FirstPromptId, "UserPromptSubmit", Payload(new { prompt = "First" })),
            new MemoryAttachmentAddedV1(FirstPromptId, Image(null, 1)),
            new CodexPromptHookRecordedV1(ThreadId, FirstPromptId, "UserPromptSubmit", Payload(new { prompt = "Second" }))
        );

        var result = await new GetMemoryLightConversationQuery(handler, SandboxTargets)
        {
            MemoryId = MemoryId.Value
        }.Execute(Executor);

        Assert.NotNull(result);
        Assert.Equal(
            ["First", $"Second\n\n![image.png]({AttachmentRoutes.Content(ImageId)})"],
            result.Prompts.Single().Messages.Select(message => message.Text).ToList()
        );
    }

    [Fact]
    public async Task Light_conversation_returns_the_summary_and_sandbox_target_of_the_session()
    {
        var handler = await CreateHandler(
            new ClaudePromptHookRecordedV1(ThreadId, FirstPromptId, "SessionStart", Payload(new { cwd = "/workspace" })),
            new ClaudePromptHookRecordedV1(
                ThreadId,
                FirstPromptId,
                "UserPromptSubmit",
                Payload(new { prompt = "Go", kb_sandbox_id = Sandbox.SandboxId.Value.ToString() })
            ),
            new ChatSummaryAddedV1("Session summary")
        );

        var result = await new GetMemoryLightConversationQuery(handler, SandboxTargets)
        {
            MemoryId = MemoryId.Value
        }.Execute(Executor);

        Assert.NotNull(result);
        Assert.Equal("Session summary", result.Summary);
        Assert.Equal(Sandbox.SandboxId.Value.ToString(), result.SandboxId);
        Assert.Equal(
            (Sandbox.ProjectId.Value, "KB", Sandbox.SandboxId.Value, Sandbox.AgentId, "/repos/kb"),
            (result.SandboxTarget!.ProjectId, result.SandboxTarget.ProjectName, result.SandboxTarget.Sandbox.Id,
                result.SandboxTarget.Sandbox.AgentId, result.SandboxTarget.Sandbox.RepositoryPath)
        );
    }

    [Fact]
    public async Task Prompt_tool_calls_return_every_tool_call_with_its_payload()
    {
        var handler = await CreateHandler(
            new ClaudePromptHookRecordedV1(ThreadId, FirstPromptId, "UserPromptSubmit", Payload(new { prompt = "Go" })),
            new ClaudeToolCallRecordedV1(
                ThreadId,
                FirstPromptId,
                "Read",
                "toolu_1",
                Payload(new { tool_input = new { file_path = "Program.cs", description = "Read the entry point" }, cwd = "/repo" })
            ),
            new ClaudeToolCallRecordedV1(ThreadId, FirstPromptId, "Edit", "toolu_2", Payload(new { tool_input = "Startup.cs" }))
        );

        var result = await new GetMemoryPromptToolCallsQuery(handler)
        {
            MemoryId = MemoryId.Value,
            PromptId = FirstPromptId.Value
        }.Execute(Executor);

        Assert.NotNull(result);
        Assert.Equal(
            [(0, "Read", "toolu_1"), (1, "Edit", "toolu_2")],
            result.Select(toolCall => (toolCall.ToolCallIndex, toolCall.ToolName, toolCall.ToolUseId)).ToList()
        );
        Assert.Equal("Read the entry point", result[0].Description);
        Assert.Contains("Program.cs", result[0].PayloadJson);
        Assert.DoesNotContain("/repo", result[0].PayloadJson);
    }

    [Fact]
    public async Task Prompt_hooks_return_every_raw_hook_payload()
    {
        var handler = await CreateHandler(
            new ClaudePromptHookRecordedV1(ThreadId, FirstPromptId, "UserPromptSubmit", Payload(new { prompt = "Go" })),
            new ClaudePromptHookRecordedV1(ThreadId, FirstPromptId, "Stop", Payload(new { last_assistant_message = "Done" }))
        );

        var result = await new GetMemoryPromptHooksQuery(handler)
        {
            MemoryId = MemoryId.Value,
            PromptId = FirstPromptId.Value
        }.Execute(Executor);

        Assert.NotNull(result);
        Assert.Equal(
            [(0, "UserPromptSubmit"), (1, "Stop")],
            result.Select(hook => (hook.HookIndex, hook.HookEventName)).ToList()
        );
        Assert.Contains("Done", result[1].PayloadJson);
    }

    [Theory]
    [InlineData("light", false)]
    [InlineData("tools", false)]
    [InlineData("tools", true)]
    [InlineData("hooks", false)]
    [InlineData("hooks", true)]
    public async Task Queries_return_null_for_an_unknown_memory_or_prompt(
        string query,
        bool memoryExists
    )
    {
        var handler = memoryExists
            ? await CreateHandler(
                new ClaudePromptHookRecordedV1(ThreadId, FirstPromptId, "UserPromptSubmit", Payload(new { prompt = "Go" }))
            )
            : await CreateHandler();

        object? result = query switch
        {
            "light" => await new GetMemoryLightConversationQuery(handler, SandboxTargets) { MemoryId = MemoryId.Value }
                .Execute(Executor),
            "tools" => await new GetMemoryPromptToolCallsQuery(handler)
                {
                    MemoryId = MemoryId.Value,
                    PromptId = SecondPromptId.Value
                }
                .Execute(Executor),
            _ => await new GetMemoryPromptHooksQuery(handler)
                {
                    MemoryId = MemoryId.Value,
                    PromptId = SecondPromptId.Value
                }
                .Execute(Executor)
        };

        Assert.Null(result);
    }

    private static JsonElement Payload(object value) =>
        JsonSerializer.SerializeToElement(value);

    private static MemoryAttachment Image(string? placeholder, int? userMessageIndex) =>
        new()
        {
            Id = new AttachmentId(ImageId),
            Name = "image.png",
            Size = 10,
            FileType = "image/png",
            Extension = ".png",
            Placeholder = placeholder,
            UserMessageIndex = userMessageIndex
        };

    private static async Task<StateMachineHandler> CreateHandler(params IEvent[] events)
    {
        var handler = new StateMachineHandler(
            new StateCalculator(
                new OrderNumberHelper(),
                new MemoryStateDataProvider(),
                new EmptyEventValidatorProvider(),
                new TestStateMachineDefinitionProvider()
            ),
            new InMemoryEventStoreWithOutbox()
        );

        foreach (var eventData in events)
            await handler.ExecuteEvents(
                EventPayload.Create(Executor.Id, MemoryId, StateMachineIds.Memory, eventData)
            );

        return handler;
    }

    private sealed class InMemoryEventStoreWithOutbox : IEventStoreWithOutbox
    {
        private readonly Dictionary<AggregateId, List<EventPayload>> _events = [];

        public Task Write(Dictionary<AggregateId, StateInfo> stateInfos)
        {
            foreach (var (aggregateId, stateInfo) in stateInfos)
            {
                if (!_events.TryGetValue(aggregateId, out var events))
                    _events.Add(aggregateId, events = []);

                events.AddRange(stateInfo.LastExecutedPayloads);
            }

            return Task.CompletedTask;
        }

        public Task<Dictionary<AggregateId, List<EventPayload>>> GetEvents(
            List<AggregateId> aggregateIds
        ) =>
            Task.FromResult(
                aggregateIds.ToDictionary(
                    aggregateId => aggregateId,
                    aggregateId => _events.TryGetValue(aggregateId, out var events)
                        ? events.ToList()
                        : []
                )
            );
    }

    private sealed class StubSandboxTargets(SandboxTarget target) : ISandboxTargets
    {
        public Task<SandboxTarget?> Find(SandboxId sandboxId) =>
            Task.FromResult(sandboxId == target.SandboxId ? target : null);
    }

    private sealed class MemoryStateDataProvider : IStateDataProvider
    {
        public object GetStateDataByStateMachine(string stateMachineId, AggregateId aggregateId) =>
            new MemoryStateData(aggregateId);
    }

    private sealed class EmptyEventValidatorProvider : IEventValidatorProvider
    {
        public List<IPreEventValidator> GetPreEventStateValidators(EventPayload payload) => [];

        public List<IPostEventValidator> GetPostEventStateValidators(EventPayload payload) => [];
    }
}
