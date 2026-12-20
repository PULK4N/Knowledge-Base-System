using EventSourcing.Shared.Exceptions;
using EventSourcing.Shared.Models;
using MemoryModule.Domain.Events;
using MemoryModule.Domain.Models;
using ProjectModule.Shared;

namespace MemoryModule.Domain.Tests;

[Collection("Memory definitions")]
public sealed class MemoryProjectAssignedTests
{
    [Fact]
    public async Task Replay_preserves_the_project()
    {
        var store = new MemoryTestStore();
        var id = AggregateId.New();
        var project = new ProjectId(Guid.NewGuid());
        await store.Append(id, new CodexCommentaryRecordedV1(
            new ThreadId(Guid.NewGuid()), new PromptId(Guid.NewGuid()), "item", "Checking"));

        await store.Append(id, new MemoryProjectAssignedV1(project));

        Assert.Equal(project, (await store.Read(id)).ProjectId);
    }

    [Theory]
    [InlineData("project")]
    [InlineData("sandbox")]
    [InlineData("empty")]
    public async Task Empty_or_repeated_assignment_writes_nothing(string existing)
    {
        var store = new MemoryTestStore();
        var id = AggregateId.New();
        await store.Append(id, new CodexCommentaryRecordedV1(
            new ThreadId(Guid.NewGuid()), new PromptId(Guid.NewGuid()), "item", "Checking"));
        if (existing == "project")
            await store.Append(id, new MemoryProjectAssignedV1(new ProjectId(Guid.NewGuid())));
        if (existing == "sandbox")
            await store.Append(id, new MemorySandboxAssignedV1(new ProjectId(Guid.NewGuid()), new SandboxId(Guid.NewGuid())));
        var count = store.Written.Count;
        var candidate = new ProjectId(existing == "empty" ? Guid.Empty : Guid.NewGuid());

        await Assert.ThrowsAsync<EventValidationException>(() =>
            store.Append(id, new MemoryProjectAssignedV1(candidate)));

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
            "memory-state-machine", new MemoryProjectAssignedV1(new ProjectId(Guid.NewGuid())));

        Assert.False(new Validators.MemoryProjectCanBeAssignedValidator().Validate(memory, payload).Succeded);
    }
}
