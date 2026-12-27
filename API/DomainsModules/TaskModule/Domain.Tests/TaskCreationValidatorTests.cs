using TaskModule.Domain.Events;
using TaskModule.Domain.Validators;
using EventSourcing.Core;
using EventSourcing.Persistence.Interfaces;
using EventSourcing.Shared.Exceptions;
using EventSourcing.Shared.Interfaces;
using EventSourcing.Shared.Models;
using static TaskModule.Domain.Tests.AgentTaskAssignment;

namespace TaskModule.Domain.Tests;

public sealed class TaskCreationValidatorTests
{
    private static readonly AgentTaskDefinition Agent = new(Developer, Sandbox, DeveloperAgent, "Review.", null);
    private static readonly ScriptTask Script = new(Tester, "/repo", "sh", "dotnet test");
    private static readonly TaskCreatedV1 Chat = TaskCreatedFactory.ForChat(Root, Sandbox, Coordinator, RootThread);
    private static readonly TaskCreatedV1 Sequence = new([new([Agent], []), new([], [Script])]);
    private const string Invalid = nameof(TaskDefinitionValidator);
    private const string Exists = nameof(AssignmentMustBeNewValidator);
    private const string Waiting = nameof(AssignmentMustBeStartedValidator);

    public static TheoryData<IEvent?, IEvent, string?> Cases => new()
    {
        { null, Chat, null },
        { null, Sequence, null },
        { null, new TaskCreatedV1([new([Agent], [Script])]), null },
        { null, ScriptOnly(Script), null },
        { null, AgentOnly(Agent), null },
        { null, new TaskCreatedV1([]), Invalid },
        { null, new TaskCreatedV1([new([], [])]), Invalid },
        { null, new TaskCreatedV1([new([Agent], []), new([Agent], [])]), Invalid },
        { null, new TaskCreatedV1([new([], [Script, Script])]), Invalid },
        { null, new TaskCreatedV1([new([Agent], [Script with { Id = Developer }])]), Invalid },
        { null, AgentOnly(Agent with { Id = default }), Invalid },
        { null, AgentOnly(Agent with { AgentId = default }), Invalid },
        { null, AgentOnly(Agent with { SandboxId = default }), Invalid },
        { null, AgentOnly(Agent with { Prompt = " " }), Invalid },
        { null, AgentOnly(Agent with { ThreadId = DeveloperThread }), Invalid },
        { null, AgentOnly(Agent with { Id = Root }), Invalid },
        { null, TaskCreatedFactory.ForChat(Root, Sandbox, Coordinator, Guid.Empty), Invalid },
        { null, new TaskCreatedV1([Chat.Steps[0], new([], [Script])]), Invalid },
        { null, ScriptOnly(Script with { Id = Root }), Invalid },
        { null, ScriptOnly(Script with { Id = default }), Invalid },
        { null, ScriptOnly(Script with { RepositoryPath = "" }), Invalid },
        { null, ScriptOnly(Script with { Shell = "" }), Invalid },
        { null, ScriptOnly(Script with { Script = " " }), Invalid },
        { Created(), Sequence, Exists },
        { Sequence, Created(), Exists },
        { Chat, Chat, Exists },
        { Sequence, new AgentTaskThreadBoundV1(Developer, DeveloperThread), Waiting },
        { Sequence, new AgentTaskNoteAddedV1(Developer, "Note"), Waiting },
        { Sequence, new AgentTaskCompletedV1(Developer, "Done"), Waiting },
        { Sequence, Spawned(Developer, Root), nameof(AssignmentMustBeActiveValidator) }
    };

    [Theory]
    [MemberData(nameof(Cases))]
    public async Task Creation_rules_run_before_writing(IEvent? initial, IEvent change, string? rejectedBy)
    {
        var store = new Store();
        var handler = new StateMachineHandler(TaskReplayTests.Calculator(), store);
        if (initial is not null)
            await handler.ExecuteEvents(Payload(initial));

        var count = store.Written.Count;
        var execute = () => handler.ExecuteEvents(Payload(change));
        if (rejectedBy is null)
        {
            await execute();
            Assert.Equal(change, Assert.Single(store.Written).EventData);
            return;
        }

        var failure = await Assert.ThrowsAsync<EventValidationException>(execute);
        Assert.Contains(failure.ValidationResults, result => result.ValidatorName == rejectedBy);
        Assert.Equal(count, store.Written.Count);
    }

    private static TaskCreatedV1 AgentOnly(AgentTaskDefinition agent) => new([new([agent], [])]);
    private static TaskCreatedV1 ScriptOnly(ScriptTask script) => new([new([], [script])]);

    private sealed class Store : IEventStoreWithOutbox
    {
        public List<EventPayload> Written { get; } = [];

        public Task<Dictionary<AggregateId, List<EventPayload>>> GetEvents(List<AggregateId> aggregateIds) =>
            Task.FromResult(aggregateIds.ToDictionary(id => id,
                id => Written.Where(payload => payload.EventExecutionInfo.AggregateId == id).ToList()));

        public Task Write(Dictionary<AggregateId, StateInfo> stateInfos)
        {
            Written.AddRange(stateInfos.Values.SelectMany(state => state.LastExecutedPayloads));
            return Task.CompletedTask;
        }
    }
}
