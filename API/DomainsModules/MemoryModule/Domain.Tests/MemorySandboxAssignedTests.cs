using EventSourcing.Shared.Models;
using MemoryModule.Domain.Events;
using MemoryModule.Domain.Models;
using ProjectModule.Shared;

namespace MemoryModule.Domain.Tests;

[Collection("Memory definitions")]
public sealed class MemorySandboxAssignedTests
{
    [Fact]
    public async Task Replay_preserves_the_thread_and_its_sandbox()
    {
        var store = new MemoryTestStore();
        var thread = new ThreadId(Guid.NewGuid());
        var sandbox = new SandboxId(Guid.NewGuid());
        var id = AggregateId.FromDatabaseGuid(Guid.NewGuid());
        await store.Append(id, new CodexCommentaryRecordedV1(thread, new PromptId(Guid.NewGuid()), "item", "Checking"));
        Assert.Null((await store.Read(id)).SandboxId);

        await store.Append(id, new MemorySandboxAssignedV1(sandbox));

        var memory = await store.Read(id);
        Assert.Equal(thread, memory.ThreadId);
        Assert.Equal(sandbox, memory.SandboxId);
    }
}
