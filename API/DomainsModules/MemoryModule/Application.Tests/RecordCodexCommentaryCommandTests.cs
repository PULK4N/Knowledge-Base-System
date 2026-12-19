using ActionModule.Shared.Models;
using EventSourcing.Core;
using EventSourcing.Core.Interfaces;
using EventSourcing.Core.Providers;
using EventSourcing.Persistence.Interfaces;
using EventSourcing.Shared.Containers;
using EventSourcing.Shared.Models;
using IdentityModule.Shared;
using MemoryModule.Application.Commands;
using MemoryModule.Domain;
using MemoryModule.Domain.Events;
using MemoryModule.Domain.Models;
using Shared.Interfaces;
using UUIDNext;
using StateMachineIds = SharedModule.Constants.StateMachineIds;

namespace MemoryModule.Application.Tests;

[Collection(EventTypeRegistrationCollection.Name)]
public sealed class RecordCodexCommentaryCommandTests
{
    private static readonly ThreadId ThreadId =
        new(Guid.Parse("019fb72e-e0c3-7452-b32b-5bbf65433c98"));

    private static readonly PromptId PromptId =
        new(Guid.Parse("019fb72e-e3c3-7093-a89d-050d309ca4ac"));

    private static readonly Executor Executor =
        new()
        {
            Id = EventExecutor.FromDatabaseGuid(
                Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa")
            ),
            Permissions = [Permissions.MemoryWrite]
        };

    static RecordCodexCommentaryCommandTests()
    {
        EventTypeContainer.AddEventType(typeof(CodexCommentaryRecordedV1));
        EventTypeContainer.AddEventType(typeof(SessionAggregateMapAddedV1));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Execute_RecordsCommentaryOnTheSessionPrompt(bool sessionExists)
    {
        DatabaseFriendlyGuidGenerator.SetDefaultGuidGenerationDatabase(Database.SqlServer);
        var eventStore = new InMemoryEventStoreWithOutbox();
        var handler = CreateHandler(eventStore);
        if (sessionExists)
            await CreateCommand(handler, "item-1", "Earlier").Execute(Executor);

        await CreateCommand(handler, "item-2", "Checking the log").Execute(Executor);

        var memory = (MemoryStateData)eventStore.LastWritten.Values
            .Single(stateInfo => stateInfo.StateData is MemoryStateData)
            .StateData;
        Assert.Equal(ThreadId, memory.ThreadId);
        Assert.Equal(
            sessionExists ? ["item-1", "item-2"] : ["item-2"],
            memory.ChatPrompts[PromptId].Commentaries.Select(commentary => commentary.ItemId)
        );
        Assert.Single(eventStore.Written, payload => payload.EventData is SessionAggregateMapAddedV1);
    }

    [Fact]
    public async Task Execute_CommentaryAlreadyRecorded_SucceedsWithoutAnEvent()
    {
        DatabaseFriendlyGuidGenerator.SetDefaultGuidGenerationDatabase(Database.SqlServer);
        var eventStore = new InMemoryEventStoreWithOutbox();
        var handler = CreateHandler(eventStore);
        await CreateCommand(handler, "item-2", "Checking the log").Execute(Executor);
        var writtenBefore = eventStore.Written.Count;

        await CreateCommand(handler, "item-2", "Checking the log").Execute(Executor);

        Assert.Equal(writtenBefore, eventStore.Written.Count);
    }

    [Theory]
    [InlineData("item-2", "Checking the log", true)]
    [InlineData("", "Checking the log", false)]
    [InlineData("item-2", " ", false)]
    public async Task CanExecute_RequiresItemIdAndText(string itemId, string text, bool expected)
    {
        var command = CreateCommand(CreateHandler(new InMemoryEventStoreWithOutbox()), itemId, text);

        Assert.Equal(expected, await command.CanExecute(Executor));
    }

    private static RecordCodexCommentaryCommand CreateCommand(
        StateMachineHandler handler,
        string itemId,
        string text
    ) =>
        new(handler)
        {
            ThreadId = ThreadId,
            PromptId = PromptId,
            ItemId = itemId,
            Text = text
        };

    private static StateMachineHandler CreateHandler(InMemoryEventStoreWithOutbox eventStore) =>
        new(
            new StateCalculator(
                new OrderNumberHelper(),
                new MemoryStateDataProvider(),
                new EmptyEventValidatorProvider(),
                new TestStateMachineDefinitionProvider()
            ),
            eventStore
        );

    private sealed class InMemoryEventStoreWithOutbox : IEventStoreWithOutbox
    {
        private readonly Dictionary<AggregateId, List<EventPayload>> _events = [];

        public Dictionary<AggregateId, StateInfo> LastWritten { get; private set; } = [];

        public List<EventPayload> Written { get; } = [];

        public Task Write(Dictionary<AggregateId, StateInfo> stateInfos)
        {
            LastWritten = stateInfos;
            foreach (var (aggregateId, stateInfo) in stateInfos)
            {
                if (!_events.TryGetValue(aggregateId, out var events))
                    _events.Add(aggregateId, events = []);

                events.AddRange(stateInfo.LastExecutedPayloads);
                Written.AddRange(stateInfo.LastExecutedPayloads);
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

    private sealed class MemoryStateDataProvider : IStateDataProvider
    {
        public object GetStateDataByStateMachine(string stateMachineId, AggregateId aggregateId) =>
            stateMachineId switch
            {
                StateMachineIds.SessionAggregateMap => new SessionAggregateMapStateData(aggregateId),
                StateMachineIds.Memory => new MemoryStateData(aggregateId),
                _ => throw new InvalidOperationException()
            };
    }

    private sealed class EmptyEventValidatorProvider : IEventValidatorProvider
    {
        public List<IPreEventValidator> GetPreEventStateValidators(EventPayload payload) => [];

        public List<IPostEventValidator> GetPostEventStateValidators(EventPayload payload) => [];
    }
}
