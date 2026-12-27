using System.Text.Json.Nodes;
using EventSourcing.Persistence.Models;
using EventSourcing.Shared.Exceptions;
using EventSourcing.Shared.Models;
using IdentityModule.Shared;
using MemoryModule.Domain.Events;
using MemoryModule.Domain.Models;
using ProjectModule.Shared;
using TaskModule.Shared;

namespace MemoryModule.Domain.Tests;

[Collection("Memory definitions")]
public sealed class MemoryTaskTests
{
    private static readonly ThreadId Thread = new(Guid.NewGuid());
    private static readonly ProjectId Project = new(Guid.NewGuid());
    private static readonly SandboxId Sandbox = new(Guid.NewGuid());
    private static readonly UserId Agent = new(Guid.NewGuid());

    [Fact]
    public async Task Sandbox_assignment_records_the_agent_that_sent_the_hook()
    {
        var store = new MemoryTestStore();
        var id = AggregateId.New();
        await store.Append(id, new CodexCommentaryRecordedV1(Thread, new PromptId(Guid.NewGuid()), "item", "Checking"));

        await store.Append(id, new MemorySandboxAssignedV1(Project, Sandbox), EventExecutor.FromDatabaseGuid(Agent.Value));

        Assert.Equal(Agent, (await store.Read(id)).AgentId);
    }

    [Fact]
    public async Task Stored_v1_assignment_and_archive_preserve_the_original_task_id_format()
    {
        var store = new MemoryTestStore();
        var sessionId = AggregateId.New();
        var taskId = new TaskId(Guid.Parse("10000000-0000-0000-0000-000000000001"));
        // Pin the pre-rename JSON independently of the current ID types and event constructors.
        var assignment = new SerializedEventPayload
        {
            EventName = "MemoryTaskAssignedV1",
            SerializedJsonData = """
                {
                  "ThreadId":   {"Value":"20000000-0000-0000-0000-000000000002"},
                  "ProjectId":  {"Value":"30000000-0000-0000-0000-000000000003"},
                  "SandboxId":  {"Value":"40000000-0000-0000-0000-000000000004"},
                  "AgentId":    {"Value":"50000000-0000-0000-0000-000000000005"},
                  "TaskId":     {"Value":"10000000-0000-0000-0000-000000000001"},
                  "RootTaskId": {"Value":"10000000-0000-0000-0000-000000000001"}
                }
                """
        };
        var archive = new SerializedEventPayload
        {
            EventName = "MemoryRootTaskArchivedV1",
            SerializedJsonData = """{"TaskId":{"Value":"10000000-0000-0000-0000-000000000001"}}"""
        };

        await store.Append(sessionId, assignment.Deserialize().EventData);
        var assignedMemory = await store.Read(sessionId);
        Assert.Equal(taskId, assignedMemory.TaskId);
        Assert.Equal(taskId, assignedMemory.RootTaskId);

        var archivedEvent = Assert.IsType<MemoryRootTaskArchivedV1>(archive.Deserialize().EventData);
        Assert.Equal(taskId, archivedEvent.TaskId);
        await store.Append(sessionId, archivedEvent);
        var archivedMemory = await store.Read(sessionId);
        Assert.Null(archivedMemory.TaskId);
        Assert.Null(archivedMemory.RootTaskId);
        Assert.Equal(taskId, Assert.Single(archivedMemory.RootTaskAssignments.Keys));

        Assert.Collection(store.Written,
            payload => AssertStoredFormat(assignment, payload),
            payload => AssertStoredFormat(archive, payload));
    }

    private static void AssertStoredFormat(SerializedEventPayload original, EventPayload payload)
    {
        var saved = SerializedEventPayload.FromPayload(payload);
        Assert.Equal(original.EventName, saved.EventName);
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(original.SerializedJsonData), JsonNode.Parse(saved.SerializedJsonData)));
    }

    [Fact]
    public async Task Root_session_takes_a_new_assignment_after_archiving_the_last_one()
    {
        var store = new MemoryTestStore();
        var id = AggregateId.New();
        var first = new TaskId(Guid.NewGuid());
        var second = new TaskId(Guid.NewGuid());

        await store.Append(id, Assigned(first, first));
        await store.Append(id, new MemoryRootTaskArchivedV1(first));
        await store.Append(id, Assigned(second, second));

        var memory = await store.Read(id);
        Assert.Equal((Agent, (TaskId?)second, (TaskId?)second), (memory.AgentId!.Value, memory.TaskId, memory.RootTaskId));
        Assert.Equal([first, second], memory.RootTaskAssignments.Keys);
    }

    [Fact]
    public async Task Child_session_keeps_its_task_and_cannot_be_archived_or_reassigned()
    {
        var store = new MemoryTestStore();
        var id = AggregateId.New();
        var root = new TaskId(Guid.NewGuid());
        var child = new TaskId(Guid.NewGuid());
        await store.Append(id, Assigned(child, root));

        await Assert.ThrowsAsync<EventValidationException>(() => store.Append(id, new MemoryRootTaskArchivedV1(child)));
        await Assert.ThrowsAsync<EventValidationException>(() => store.Append(id, Assigned(root, root)));
        Assert.Single(store.Written);
    }

    [Fact]
    public async Task Session_of_another_agent_cannot_join_an_assignment()
    {
        var store = new MemoryTestStore();
        var id = AggregateId.New();
        await store.Append(id, new CodexCommentaryRecordedV1(Thread, new PromptId(Guid.NewGuid()), "item", "Checking"));
        await store.Append(id, new MemorySandboxAssignedV1(Project, Sandbox), EventExecutor.FromDatabaseGuid(Guid.NewGuid()));
        var task = new TaskId(Guid.NewGuid());

        await Assert.ThrowsAsync<EventValidationException>(() => store.Append(id, Assigned(task, task)));
    }

    private static MemoryTaskAssignedV1 Assigned(TaskId task, TaskId root) =>
        new(Thread, Project, Sandbox, Agent, task, root);
}
