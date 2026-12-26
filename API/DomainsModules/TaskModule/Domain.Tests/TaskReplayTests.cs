using System.Text.Json;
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

    [Fact]
    public void Stored_v1_chat_replays_both_replies_in_one_thread_and_completes_only_with_the_coordinator()
    {
        var definitions = new YamlStateMachineDefinitionProvider(Path.Combine(AppContext.BaseDirectory, "StateMachines"));
        var calculator = new StateCalculator(new OrderNumberHelper(), new StateProvider(),
            new EventValidatorProvider(definitions), definitions);

        // Pin the stored names and fields independently of today's event constructors.
        List<EventPayload> history =
        [
            Stored("AgentTaskCreatedV1", new { SandboxId = Sandbox, AgentId = Coordinator, ThreadId = RootThread }),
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

    private static EventPayload Stored(string name, object data) =>
        Payload((IEvent)JsonSerializer.Deserialize(JsonSerializer.Serialize(data), EventTypeContainer.GetEventType(name))!);

    private sealed class StateProvider : IStateDataProvider
    {
        public object GetStateDataByStateMachine(string stateMachineId, AggregateId aggregateId) =>
            new TaskStateData(aggregateId);
    }
}
