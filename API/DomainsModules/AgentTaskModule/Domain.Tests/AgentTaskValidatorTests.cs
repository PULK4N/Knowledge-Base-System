using AgentTaskModule.Domain.Events;
using AgentTaskModule.Domain.Validators;
using AgentTaskModule.Shared;
using EventSourcing.Shared.Interfaces;
using Shared.Interfaces;
using static AgentTaskModule.Domain.Tests.AgentTaskAssignment;

namespace AgentTaskModule.Domain.Tests;

public sealed class AgentTaskValidatorTests
{
    private static readonly AgentTaskId Unknown = new(Guid.Parse("90000000-0000-0000-0000-000000000000"));

    public static TheoryData<IPreEventValidator, IEvent[], IEvent, bool> Cases => new()
    {
        { new AgentTaskMustExistValidator(), [], new AgentTaskNoteAddedV1(Developer, "Note"), true },
        { new AgentTaskMustExistValidator(), [], new AgentTaskNoteAddedV1(Unknown, "Note"), false },

        { new AgentTaskMustBeActiveValidator(), [], new AgentTaskCompletedV1(Developer, "Done."), true },
        { new AgentTaskMustBeActiveValidator(), [Completed(Tester)], new AgentTaskNoteAddedV1(Tester, "Note"), false },

        { new AgentTaskMustBeCompletedValidator(), [Completed(Tester)], new AgentTaskReopenedV1(Tester, "Again"), true },
        { new AgentTaskMustBeCompletedValidator(), [], new AgentTaskReopenedV1(Tester, "Again"), false },

        { new AgentTaskMustBeChildValidator(), [], new AgentTaskResultHandledV1(Developer), true },
        { new AgentTaskMustBeChildValidator(), [], new AgentTaskResultHandledV1(Root), false },

        { new AgentTaskThreadMustBeUnboundValidator(), [], new AgentTaskThreadBoundV1(Developer, DeveloperThread), true },
        { new AgentTaskThreadMustBeUnboundValidator(), [], new AgentTaskThreadBoundV1(Root, DeveloperThread), false },

        { new AgentTaskChildrenMustBeFinishedValidator(), [], new AgentTaskCompletedV1(Tester, "Done."), true },
        { new AgentTaskChildrenMustBeFinishedValidator(), [], new AgentTaskCompletedV1(Developer, "Done."), false },
        { new AgentTaskChildrenMustBeFinishedValidator(), [Completed(Tester)], new AgentTaskCompletedV1(Developer, "Done."), false },
        { new AgentTaskChildrenMustBeFinishedValidator(), [Completed(Tester), new AgentTaskResultHandledV1(Tester)],
            new AgentTaskCompletedV1(Developer, "Done."), true },

        { new AssignmentMustBeActiveValidator(), [], new AgentTaskReopenedV1(Tester, "Again"), true },
        { new AssignmentMustBeActiveValidator(), [Completed(Tester), new AgentTaskResultHandledV1(Tester),
            Completed(Developer), new AgentTaskResultHandledV1(Developer), Completed(Root)],
            new AgentTaskReopenedV1(Tester, "Again"), false },

        { new SpawnedAgentTasksMustBeNewValidator(), [], Spawned(Tester, Unknown), true },
        { new SpawnedAgentTasksMustBeNewValidator(), [], Spawned(Developer, Tester), false },
        { new SpawnedAgentTasksMustBeNewValidator(), [], new AgentTasksSpawnedV1(Developer, []), false },
        { new SpawnedAgentTasksMustBeNewValidator(), [],
            new AgentTasksSpawnedV1(Developer, [new SpawnedAgentTask(Unknown, DeveloperAgent, " ")]), false }
    };

    [Theory]
    [MemberData(nameof(Cases))]
    public void Validator_accepts_or_rejects_the_event(IPreEventValidator validator, IEvent[] before, IEvent change, bool valid)
    {
        var state = Replay([.. Tree(), .. before]);

        var result = validator.Validate(state, Payload(change));

        Assert.Equal(valid, result.Succeded);
        Assert.Equal(valid, string.IsNullOrEmpty(result.FailureReason));
    }

    private static IEvent Completed(AgentTaskId task) => new AgentTaskCompletedV1(task, "Done.");
}
