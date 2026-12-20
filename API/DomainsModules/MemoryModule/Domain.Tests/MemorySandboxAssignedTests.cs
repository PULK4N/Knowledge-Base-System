using EventSourcing.Shared.Exceptions;
using EventSourcing.Shared.Models;
using MemoryModule.Domain.Events;
using MemoryModule.Domain.Models;
using ProjectModule.Shared;

namespace MemoryModule.Domain.Tests;

[Collection("Memory definitions")]
public sealed class MemorySandboxAssignedTests
{
    [Fact]
    public async Task Replay_preserves_the_thread_and_its_project_and_sandbox()
    {
        var store = new MemoryTestStore();
        var thread = new ThreadId(Guid.NewGuid());
        var project = new ProjectId(Guid.NewGuid());
        var sandbox = new SandboxId(Guid.NewGuid());
        var id = AggregateId.FromDatabaseGuid(Guid.NewGuid());
        await store.Append(id, new CodexCommentaryRecordedV1(thread, new PromptId(Guid.NewGuid()), "item", "Checking"));
        Assert.Null((await store.Read(id)).SandboxId);

        await store.Append(id, new MemorySandboxAssignedV1(project, sandbox));

        var memory = await store.Read(id);
        Assert.Equal((thread, project, sandbox), (memory.ThreadId, memory.ProjectId, memory.SandboxId));
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public async Task Empty_or_repeated_assignment_writes_nothing(bool alreadyAssigned, bool emptyProject)
    {
        var store = new MemoryTestStore();
        var id = AggregateId.New();
        await store.Append(id, new CodexCommentaryRecordedV1(
            new ThreadId(Guid.NewGuid()), new PromptId(Guid.NewGuid()), "item", "Checking"));
        if (alreadyAssigned)
            await store.Append(id, new MemorySandboxAssignedV1(new ProjectId(Guid.NewGuid()), new SandboxId(Guid.NewGuid())));
        var count = store.Written.Count;
        var project = new ProjectId(emptyProject ? Guid.Empty : Guid.NewGuid());
        var candidate = new SandboxId(alreadyAssigned || emptyProject ? Guid.NewGuid() : Guid.Empty);

        await Assert.ThrowsAsync<EventValidationException>(() =>
            store.Append(id, new MemorySandboxAssignedV1(project, candidate)));

        Assert.Equal(count, store.Written.Count);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Missing_thread_or_deleted_memory_is_rejected(bool deleted)
    {
        var id = AggregateId.FromDatabaseGuid(Guid.NewGuid());
        var memory = new MemoryStateData(id)
        {
            ThreadId = deleted ? new ThreadId(Guid.NewGuid()) : default,
            IsDeleted = deleted
        };
        var payload = EventPayload.Create(EventExecutor.FromDatabaseGuid(Guid.NewGuid()), id,
            "memory-state-machine", new MemorySandboxAssignedV1(new ProjectId(Guid.NewGuid()), new SandboxId(Guid.NewGuid())));

        Assert.False(new Validators.MemorySandboxCanBeAssignedValidator().Validate(memory, payload).Succeded);
    }
}
