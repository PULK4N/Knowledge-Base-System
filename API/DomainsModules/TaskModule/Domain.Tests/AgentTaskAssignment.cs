using TaskModule.Domain.Events;
using TaskModule.Shared;
using EventSourcing.Shared.Interfaces;
using EventSourcing.Shared.Models;
using IdentityModule.Shared;
using ProjectModule.Shared;

namespace TaskModule.Domain.Tests;

/// <summary>A coordinator root with a developer child and a tester grandchild.</summary>
internal static class AgentTaskAssignment
{
    public static readonly AggregateId StreamId = AggregateId.FromDatabaseGuid(Guid.Parse("10000000-0000-0000-0000-000000000000"));
    public static readonly TaskId Root = new(StreamId.Value);
    public static readonly TaskId Developer = new(Guid.Parse("20000000-0000-0000-0000-000000000000"));
    public static readonly TaskId Tester = new(Guid.Parse("30000000-0000-0000-0000-000000000000"));
    public static readonly UserId Coordinator = new(Guid.Parse("40000000-0000-0000-0000-000000000000"));
    public static readonly UserId DeveloperAgent = new(Guid.Parse("50000000-0000-0000-0000-000000000000"));
    public static readonly SandboxId Sandbox = new(Guid.Parse("60000000-0000-0000-0000-000000000000"));
    public static readonly Guid RootThread = Guid.Parse("70000000-0000-0000-0000-000000000000");
    public static readonly Guid DeveloperThread = Guid.Parse("80000000-0000-0000-0000-000000000000");

    public static IEvent Created() => new AgentTaskCreatedV1(Sandbox, Coordinator, RootThread);

    public static IEvent Spawned(TaskId parent, TaskId child) =>
        new AgentTasksSpawnedV1(parent, [new SpawnedAgentTask(child, DeveloperAgent, "Do the work.")]);

    /// <summary>Root → Developer → Tester.</summary>
    public static List<IEvent> Tree() => [Created(), Spawned(Root, Developer), Spawned(Developer, Tester)];

    public static TaskStateData Replay(IEnumerable<IEvent> events)
    {
        var taskStateData = new TaskStateData(StreamId);
        foreach (var change in events)
            taskStateData = (TaskStateData)change.Apply(taskStateData, Info());
        return taskStateData;
    }

    public static EventPayload Payload(IEvent eventData) =>
        EventPayload.Create(EventExecutor.FromDatabaseGuid(Coordinator.Value), StreamId, "agent-task-state-machine", eventData);

    private static EventExecutionInfo Info() => new()
    {
        AggregateId = StreamId,
        Timestamp = new DateTime(2026, 12, 20, 12, 0, 0, DateTimeKind.Utc),
        EventExecutor = EventExecutor.FromDatabaseGuid(Coordinator.Value)
    };
}
