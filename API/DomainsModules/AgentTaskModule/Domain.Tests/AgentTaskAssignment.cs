using AgentTaskModule.Domain.Events;
using AgentTaskModule.Shared;
using EventSourcing.Shared.Interfaces;
using EventSourcing.Shared.Models;
using IdentityModule.Shared;
using ProjectModule.Shared;

namespace AgentTaskModule.Domain.Tests;

/// <summary>A coordinator root with a developer child and a tester grandchild.</summary>
internal static class AgentTaskAssignment
{
    public static readonly AggregateId StreamId = AggregateId.FromDatabaseGuid(Guid.Parse("10000000-0000-0000-0000-000000000000"));
    public static readonly AgentTaskId Root = new(StreamId.Value);
    public static readonly AgentTaskId Developer = new(Guid.Parse("20000000-0000-0000-0000-000000000000"));
    public static readonly AgentTaskId Tester = new(Guid.Parse("30000000-0000-0000-0000-000000000000"));
    public static readonly UserId Coordinator = new(Guid.Parse("40000000-0000-0000-0000-000000000000"));
    public static readonly UserId DeveloperAgent = new(Guid.Parse("50000000-0000-0000-0000-000000000000"));
    public static readonly SandboxId Sandbox = new(Guid.Parse("60000000-0000-0000-0000-000000000000"));
    public static readonly Guid RootThread = Guid.Parse("70000000-0000-0000-0000-000000000000");
    public static readonly Guid DeveloperThread = Guid.Parse("80000000-0000-0000-0000-000000000000");

    public static IEvent Created() => new AgentTaskCreatedV1(Sandbox, Coordinator, RootThread);

    public static IEvent Spawned(AgentTaskId parent, AgentTaskId child) =>
        new AgentTasksSpawnedV1(parent, [new SpawnedAgentTask(child, DeveloperAgent, "Do the work.")]);

    /// <summary>Root → Developer → Tester.</summary>
    public static List<IEvent> Tree() => [Created(), Spawned(Root, Developer), Spawned(Developer, Tester)];

    public static AgentTaskStateData Replay(IEnumerable<IEvent> events)
    {
        var state = new AgentTaskStateData(StreamId);
        foreach (var change in events)
            state = (AgentTaskStateData)change.Apply(state, Info());
        return state;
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
