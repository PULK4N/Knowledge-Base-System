using EventSourcing.Core;
using EventSourcing.Shared.Exceptions;
using EventSourcing.Shared.Interfaces;
using TaskModule.Domain.Events;
using TaskModule.Domain.Validators;
using TaskModule.Shared;
using static TaskModule.Domain.Tests.AgentTaskAssignment;

namespace TaskModule.Domain.Tests;

public sealed class TaskSequenceValidatorTests
{
    private static readonly TaskId Reviewer = new(Guid.Parse("90000000-0000-0000-0000-000000000000"));
    private static readonly TaskCreatedV1 Sequence = new([
        new([new(Developer, Sandbox, DeveloperAgent, "Build.", null)], []),
        new([new(Tester, Sandbox, Coordinator, "Check.", null)], [])
    ]);
    private static readonly TaskStepStartedV1 FirstStep = new(1);
    private static readonly TaskStepStartedV1 SecondStep = new(2);
    private static readonly AgentTaskThreadBoundV1 DeveloperBound = new(Developer, DeveloperThread);
    private static readonly AgentTaskCompletedV1 DeveloperDone = new(Developer, "Built.");
    private static readonly TaskSequenceCompletedV1 Completed = new();
    private static readonly IEvent[] FirstStepFinished = [Sequence, FirstStep, DeveloperBound, DeveloperDone];
    private static readonly IEvent[] SecondStepFinished = [
        .. FirstStepFinished, SecondStep, new AgentTaskThreadBoundV1(Tester, RootThread),
        new AgentTaskCompletedV1(Tester, "Checked.")
    ];

    private static readonly TaskSequenceFailedV1 Failed = new();
    /// <summary>An agent and a script together, then a second script.</summary>
    private static readonly TaskCreatedV1 Mixed = new([
        new([new(Developer, Sandbox, DeveloperAgent, "Build.", null)], [new(Tester, "/repo", "bash", "make", 60)]),
        new([], [new(Reviewer, "/repo", "bash", "make test", 60)])
    ]);
    private static readonly TaskCreatedV1 LastScript = new([new([], [new(Tester, "/repo", "bash", "make", 60)])]);
    private static readonly IEvent[] ScriptFailed =
        [Mixed, FirstStep, DeveloperBound, DeveloperDone, new ScriptTaskFailedV1(Tester, 1, "")];

    private const string FailureRule = nameof(TaskSequenceCanFailValidator);
    private const string ScriptStartRule = nameof(ScriptTaskCanStartValidator);
    private const string ScriptEndRule = nameof(ScriptTaskCanEndValidator);
    private const string StartRule = nameof(TaskStepCanStartValidator);
    private const string CompletionRule = nameof(TaskSequenceCanCompleteValidator);
    private const string AgentRule = nameof(AgentMustBeInCurrentStepValidator);

    public static TheoryData<IEvent[], IEvent, string> RejectedChanges => new()
    {
        { [Created()], FirstStep, StartRule },
        { [Sequence], new TaskStepStartedV1(0), StartRule },
        { [Sequence], SecondStep, StartRule },
        { [Sequence, FirstStep], FirstStep, StartRule },
        { [Sequence, FirstStep, DeveloperBound], SecondStep, StartRule },
        { SecondStepFinished, new TaskStepStartedV1(3), StartRule },
        { [Mixed, FirstStep, DeveloperBound, DeveloperDone], SecondStep, StartRule },
        { [Mixed, FirstStep, new ScriptTaskSucceededV1(Tester, "")], SecondStep, StartRule },
        { ScriptFailed, SecondStep, StartRule },
        { [LastScript, FirstStep, new ScriptTaskFailedV1(Tester, 1, "")], Completed, CompletionRule },
        { [Sequence], Failed, FailureRule },
        { FirstStepFinished, Failed, FailureRule },
        { [Mixed, FirstStep, new ScriptTaskFailedV1(Tester, 1, "")], Failed, FailureRule },
        { [.. ScriptFailed, Failed], Failed, FailureRule },
        { [Mixed], new ScriptTaskStartedV1(Tester), ScriptStartRule },
        { [Mixed, FirstStep], new ScriptTaskStartedV1(Developer), ScriptStartRule },
        { [Mixed, FirstStep], new ScriptTaskStartedV1(Reviewer), ScriptStartRule },
        { [Mixed, FirstStep, new ScriptTaskStartedV1(Tester)], new ScriptTaskStartedV1(Tester), ScriptStartRule },
        { ScriptFailed, new ScriptTaskStartedV1(Tester), ScriptStartRule },
        { [Mixed], new ScriptTaskSucceededV1(Tester, ""), ScriptEndRule },
        { [Mixed, FirstStep], new ScriptTaskFailedV1(Reviewer, 1, ""), ScriptEndRule },
        { [Mixed, FirstStep], new ScriptTaskTimedOutV1(Developer, ""), ScriptEndRule },
        { ScriptFailed, new ScriptTaskCouldNotStartV1(Tester, ""), ScriptEndRule },
        { [.. ScriptFailed, Failed], new ScriptTaskInterruptedV1(Tester, ""), ScriptEndRule },
        { [Sequence], Completed, CompletionRule },
        { FirstStepFinished, Completed, CompletionRule },
        { [.. FirstStepFinished, SecondStep], Completed, CompletionRule },
        { [.. SecondStepFinished, Completed], Completed, CompletionRule },
        { [Sequence, FirstStep], new AgentTaskThreadBoundV1(Tester, RootThread), AgentRule },
        { [Sequence, FirstStep], DeveloperDone, AgentRule },
        { [Sequence, FirstStep], Spawned(Developer, Reviewer), AgentRule },
        { [Sequence, FirstStep], new AgentTaskNoteAddedV1(Developer, "Too early."), AgentRule },
        { [.. FirstStepFinished, SecondStep], new AgentTaskNoteAddedV1(Developer, "Too late."), AgentRule },
        { [Sequence, FirstStep, DeveloperBound, Spawned(Developer, Reviewer),
            new AgentTaskThreadBoundV1(Reviewer, RootThread), new AgentTaskCompletedV1(Reviewer, "Done."),
            new AgentTaskResultHandledV1(Reviewer), DeveloperDone],
            new AgentTaskReopenedV1(Reviewer, "Again."), AgentRule }
    };

    public static TheoryData<IEvent[], IEvent> AcceptedChanges => new()
    {
        { [Mixed, FirstStep], new ScriptTaskStartedV1(Tester) },
        { [Mixed, FirstStep], new ScriptTaskSucceededV1(Tester, "") },
        { [Mixed, FirstStep, new ScriptTaskStartedV1(Tester)], new ScriptTaskInterruptedV1(Tester, "") },
        { [Mixed, FirstStep, DeveloperBound, DeveloperDone, new ScriptTaskSucceededV1(Tester, "")], SecondStep },
        { [LastScript, FirstStep, new ScriptTaskSucceededV1(Tester, "")], Completed },
        { ScriptFailed, Failed }
    };

    [Theory]
    [MemberData(nameof(AcceptedChanges))]
    public async Task Valid_transition_is_written(IEvent[] history, IEvent change)
    {
        var store = new TaskTestStore();
        var handler = new StateMachineHandler(TaskReplayTests.Calculator(), store);
        await handler.ExecuteEvents(history.Select(Payload).ToList());

        await handler.ExecuteEvents(Payload(change));

        Assert.Equal(change, store.Written.Last().EventData);
    }

    [Theory]
    [MemberData(nameof(RejectedChanges))]
    public async Task Invalid_transition_leaves_the_stream_unchanged(IEvent[] history, IEvent change, string validatorName)
    {
        var store = new TaskTestStore();
        var handler = new StateMachineHandler(TaskReplayTests.Calculator(), store);
        await handler.ExecuteEvents(history.Select(Payload).ToList());

        var failure = await Assert.ThrowsAsync<EventValidationException>(() => handler.ExecuteEvents(Payload(change)));

        Assert.Contains(failure.ValidationResults, result => result.ValidatorName == validatorName && !result.Succeded);
        Assert.Equal(history, store.Written.Select(payload => payload.EventData));
    }
}
