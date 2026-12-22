using AgentTaskModule.Shared;
using EventSourcing.Shared.Exceptions;
using EventSourcing.Shared.Models;
using IdentityModule.Shared;
using MemoryModule.Domain.Events;
using MemoryModule.Domain.Models;
using ProjectModule.Shared;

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
    public async Task Root_session_takes_a_new_assignment_after_archiving_the_last_one()
    {
        var store = new MemoryTestStore();
        var id = AggregateId.New();
        var first = new AgentTaskId(Guid.NewGuid());
        var second = new AgentTaskId(Guid.NewGuid());

        await store.Append(id, Assigned(first, first));
        await store.Append(id, new MemoryRootTaskArchivedV1(first));
        await store.Append(id, Assigned(second, second));

        var memory = await store.Read(id);
        Assert.Equal((Agent, (AgentTaskId?)second, (AgentTaskId?)second), (memory.AgentId!.Value, memory.TaskId, memory.RootTaskId));
        Assert.Equal([first, second], memory.RootTaskAssignments.Keys);
    }

    [Fact]
    public async Task Child_session_keeps_its_task_and_cannot_be_archived_or_reassigned()
    {
        var store = new MemoryTestStore();
        var id = AggregateId.New();
        var root = new AgentTaskId(Guid.NewGuid());
        var child = new AgentTaskId(Guid.NewGuid());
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
        var task = new AgentTaskId(Guid.NewGuid());

        await Assert.ThrowsAsync<EventValidationException>(() => store.Append(id, Assigned(task, task)));
    }

    private static MemoryTaskAssignedV1 Assigned(AgentTaskId task, AgentTaskId root) =>
        new(Thread, Project, Sandbox, Agent, task, root);
}
