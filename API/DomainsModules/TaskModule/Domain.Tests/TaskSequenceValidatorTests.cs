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
        { [new TaskCreatedV1([new([], [new ScriptTask(Tester, "/repo", "sh", "echo ok")])])], FirstStep, StartRule },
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
