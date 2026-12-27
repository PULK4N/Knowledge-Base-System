using System.Text.Json;
using TaskModule.Domain.Events;
using TaskModule.Shared;
using EventSourcing.Core;
using EventSourcing.Core.Interfaces;
using EventSourcing.Core.Providers;
using EventSourcing.Shared.Containers;
using EventSourcing.Shared.Interfaces;
using EventSourcing.Shared.Models;
using Microsoft.Extensions.DependencyInjection;
using static TaskModule.Domain.Tests.AgentTaskAssignment;

namespace TaskModule.Domain.Tests;

public sealed class TaskReplayTests
{
    static TaskReplayTests() =>
        new ServiceCollection().RegisterEventSourcingCore(typeof(TaskStateData).Assembly);

    internal static StateCalculator Calculator()
    {
        var definitions = new YamlStateMachineDefinitionProvider(Path.Combine(AppContext.BaseDirectory, "StateMachines"));
        return new StateCalculator(new OrderNumberHelper(), new StateProvider(),
            new EventValidatorProvider(definitions), definitions);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Stored_v1_chat_replays_both_replies_in_one_thread_and_completes_only_with_the_coordinator(bool useTaskCreated)
    {
        var calculator = Calculator();

        // Pin the stored names and fields independently of today's event constructors.
        List<EventPayload> history =
        [
            useTaskCreated
                ? Stored("TaskCreatedV1", TaskCreatedFactory.ForChat(Root, Sandbox, Coordinator, RootThread))
                : Stored("AgentTaskCreatedV1", new { SandboxId = Sandbox, AgentId = Coordinator, ThreadId = RootThread }),
            Stored("AgentTasksSpawnedV1", new
            {
                ParentId = Root,
                Tasks = new List<object> { new { Id = Developer, AgentId = DeveloperAgent, Prompt = "Build." } }
            }),
            Stored("AgentTaskThreadBoundV1", new { TaskId = Developer, ThreadId = DeveloperThread }),
            Stored("AgentTaskNoteAddedV1", new { TaskId = Developer, Content = "One change." }),
            Stored("AgentTaskCompletedV1", new { TaskId = Developer, Response = "Built." }),
            Stored("AgentTaskResultHandledV1", new { TaskId = Developer }),
            Stored("AgentTaskReopenedV1", new { TaskId = Developer, Prompt = "Test." }),
            Stored("AgentTaskCompletedV1", new { TaskId = Developer, Response = "Tested." }),
            Stored("AgentTaskResultHandledV1", new { TaskId = Developer }),
            Stored("AgentTaskCompletedV1", new { TaskId = Root, Response = "All done." })
        ];
        for (var index = 0; index < history.Count; index++)
            history[index].EventExecutionInfo.OrderNumber = (uint)index + 1;

        var pendingTaskStateData = (TaskStateData)calculator.Calculate(history.SkipLast(2).ToList(), []).StateData;
        Assert.Equal(TaskRunStatus.Running, pendingTaskStateData.Status);
        Assert.True(AgentTaskHierarchy.HasUnfinishedChildren(pendingTaskStateData, pendingTaskStateData.Agents[Root]));
        Assert.False(pendingTaskStateData.Agents[Developer].CurrentAttempt.IsResultHandledByParent);

        var taskStateData = (TaskStateData)calculator.Calculate(history, []).StateData;
        Assert.Equal(TaskRunStatus.Completed, taskStateData.Status);
        Assert.Equal(Root, Assert.Single(Assert.Single(taskStateData.Steps).AgentIds));
        var coordinator = taskStateData.Agents[Root];
        Assert.Equal((Coordinator, Sandbox, (Guid?)RootThread),
            (coordinator.AgentId, coordinator.SandboxId, coordinator.CurrentAttempt.ThreadId));
        Assert.Equal("All done.", coordinator.CurrentAttempt.Response);
        Assert.False(AgentTaskHierarchy.HasUnfinishedChildren(taskStateData, coordinator));
        var child = taskStateData.Agents[Assert.Single(coordinator.Children)];
        Assert.Equal((Developer, DeveloperAgent, Sandbox), (child.Id, child.AgentId, child.SandboxId));
        Assert.Equal("One change.", Assert.Single(child.Notes).Content);
        Assert.Collection(child.Attempts,
            first => Assert.Equal(("Build.", "Built."), (first.Prompt, first.Response)),
            second => Assert.Equal(("Test.", "Tested."), (second.Prompt, second.Response)));
        Assert.All(child.Attempts, attempt =>
        {
            Assert.Equal(DeveloperThread, attempt.ThreadId);
            Assert.True(attempt.IsCompleted);
            Assert.True(attempt.IsResultHandledByParent);
        });
    }

    [Fact]
    public void Sequence_replay_advances_only_on_explicit_step_and_completion_events()
    {
        var calculator = Calculator();
        var taskCreated = new TaskCreatedV1([
            new([new(Developer, Sandbox, DeveloperAgent, "Build.", null)], []),
            new([new(Tester, Sandbox, Coordinator, "Review.", null) { IncludeEarlierResults = true }], [])
        ]);
        List<EventPayload> history =
        [
            Stored("TaskCreatedV1", taskCreated),
            Stored("TaskStepStartedV1", new { StepNumber = 1 }),
            Stored("AgentTaskThreadBoundV1", new { TaskId = Developer, ThreadId = DeveloperThread }),
            Stored("AgentTaskCompletedV1", new { TaskId = Developer, Response = "Built." }),
            Stored("TaskStepStartedV1", new { StepNumber = 2 }),
            Stored("AgentTaskThreadBoundV1", new { TaskId = Tester, ThreadId = RootThread }),
            Stored("AgentTaskCompletedV1", new { TaskId = Tester, Response = "Reviewed." }),
            Stored("TaskSequenceCompletedV1", new { })
        ];
        for (var index = 0; index < history.Count; index++)
            history[index].EventExecutionInfo.OrderNumber = (uint)index + 1;

        TaskStateData After(int eventCount) =>
            (TaskStateData)calculator.Calculate(history.Take(eventCount).ToList(), []).StateData;

        Assert.Equal(TaskRunStatus.Waiting, After(1).Status);
        Assert.Equal(1, After(2).CurrentStepNumber);
        var firstStepFinished = After(4);
        Assert.Equal(1, firstStepFinished.CurrentStepNumber);
        Assert.True(SequenceProgress.CurrentStepFinished(firstStepFinished));
        Assert.False(firstStepFinished.Agents[Developer].IncludeEarlierResults);
        Assert.True(firstStepFinished.Agents[Tester].IncludeEarlierResults);
        Assert.Null(firstStepFinished.Agents[Tester].CurrentAttempt.ThreadId);

        var secondStepStarted = After(5);
        Assert.Equal(2, secondStepStarted.CurrentStepNumber);
        Assert.False(SequenceProgress.CurrentStepFinished(secondStepStarted));
        Assert.Equal(TaskRunStatus.Running, After(7).Status);
        var completed = After(8);
        Assert.Equal(TaskRunStatus.Completed, completed.Status);
        Assert.Equal(2, completed.CurrentStepNumber);
        Assert.Equal("Built.", completed.Agents[Developer].CurrentAttempt.Response);
        Assert.Equal("Reviewed.", completed.Agents[Tester].CurrentAttempt.Response);
    }

    [Fact]
    public void Predefined_steps_replay_in_order_without_starting_or_delegating_work()
    {
        var build = new ScriptTaskDefinition(new TaskId(Guid.NewGuid()), "/repo", "bash", "dotnet build", 60);
        var check = new ScriptTaskDefinition(new TaskId(Guid.NewGuid()), "/other", "pwsh", "dotnet test", 5);
        var created = new TaskCreatedV1([
            new TaskStepDefinition([
                new AgentTaskDefinition(Developer, Sandbox, DeveloperAgent, "Review.", null),
                new AgentTaskDefinition(Tester, Sandbox, Coordinator, "Check.", null)
            ], [build]),
            new TaskStepDefinition([], [check])
        ]);
        var payload = Stored("TaskCreatedV1", created);
        payload.EventExecutionInfo.OrderNumber = 1;

        var taskStateData = (TaskStateData)Calculator().Calculate([payload], []).StateData;

        Assert.Equal(TaskRunStatus.Waiting, taskStateData.Status);
        Assert.Equal(2, taskStateData.Steps.Count);
        Assert.Equal([Developer, Tester], taskStateData.Steps[0].AgentIds);
        Assert.Equal(build.Id, Assert.Single(taskStateData.Steps[0].ScriptIds));
        Assert.Empty(taskStateData.Steps[1].AgentIds);
        Assert.Equal(check.Id, Assert.Single(taskStateData.Steps[1].ScriptIds));
        foreach (var definition in new List<ScriptTaskDefinition> { build, check })
        {
            var script = taskStateData.Scripts[definition.Id];
            Assert.Equal(definition, new ScriptTaskDefinition(
                script.Id, script.RepositoryPath, script.Shell, script.Script, script.TimeoutMinutes));
            Assert.Equal(ScriptTaskStatus.Waiting, script.Status);
        }
        Assert.Equal(2, taskStateData.Agents.Count);
        Assert.Equal(DeveloperAgent, taskStateData.Agents[Developer].AgentId);
        Assert.Equal("Review.", taskStateData.Agents[Developer].CurrentAttempt.Prompt);
        Assert.Equal("Check.", taskStateData.Agents[Tester].CurrentAttempt.Prompt);
        Assert.All(taskStateData.Agents.Values, agent =>
        {
            Assert.Equal(Sandbox, agent.SandboxId);
            Assert.Null(agent.ParentId);
            Assert.Empty(agent.Children);
            Assert.Null(Assert.Single(agent.Attempts).ThreadId);
        });
    }

    public static TheoryData<string, object, ScriptTaskStatus, int, string> ScriptEnds => new()
    {
        { "ScriptTaskSucceededV1", new { TaskId = Developer, Output = "ok" }, ScriptTaskStatus.Succeeded, 0, "ok" },
        { "ScriptTaskFailedV1", new { TaskId = Developer, ExitCode = 3, Output = "bad" }, ScriptTaskStatus.Failed, 3, "bad" },
        { "ScriptTaskTimedOutV1", new { TaskId = Developer, Output = "slow" }, ScriptTaskStatus.TimedOut, 0, "slow" },
        { "ScriptTaskCouldNotStartV1", new { TaskId = Developer, Output = "no folder" }, ScriptTaskStatus.CouldNotStart, 0, "no folder" },
        { "ScriptTaskInterruptedV1", new { TaskId = Developer, Output = "half" }, ScriptTaskStatus.Interrupted, 0, "half" }
    };

    [Theory]
    [MemberData(nameof(ScriptEnds))]
    public void Script_replay_keeps_its_result_and_ends_the_step(
        string endEvent, object endData, ScriptTaskStatus status, int exitCode, string output)
    {
        List<EventPayload> history =
        [
            Stored("TaskCreatedV1", new TaskCreatedV1([
                new([], [new ScriptTaskDefinition(Developer, "/repo", "bash", "make", 60)])])),
            Stored("TaskStepStartedV1", new { StepNumber = 1 }),
            Stored("ScriptTaskStartedV1", new { TaskId = Developer }),
            Stored(endEvent, endData)
        ];
        for (var index = 0; index < history.Count; index++)
            history[index].EventExecutionInfo.OrderNumber = (uint)index + 1;

        var started = (TaskStateData)Calculator().Calculate(history.SkipLast(1).ToList(), []).StateData;
        Assert.Equal(ScriptTaskStatus.Running, started.Scripts[Developer].Status);
        Assert.False(SequenceProgress.CurrentStepFinished(started));

        var ended = (TaskStateData)Calculator().Calculate(history, []).StateData;
        var script = ended.Scripts[Developer];
        Assert.Equal((status, exitCode, output), (script.Status, script.ExitCode, script.Output));
        Assert.True(SequenceProgress.CurrentStepFinished(ended));
        Assert.Equal(status == ScriptTaskStatus.Succeeded, SequenceProgress.CurrentStepSucceeded(ended));
        Assert.Equal(TaskRunStatus.Running, ended.Status);
    }

    private static EventPayload Stored(string name, object data) =>
        Payload((IEvent)JsonSerializer.Deserialize(JsonSerializer.Serialize(data), EventTypeContainer.GetEventType(name))!);

    private sealed class StateProvider : IStateDataProvider
    {
        public object GetStateDataByStateMachine(string stateMachineId, AggregateId aggregateId) =>
            new TaskStateData(aggregateId);
    }
}
