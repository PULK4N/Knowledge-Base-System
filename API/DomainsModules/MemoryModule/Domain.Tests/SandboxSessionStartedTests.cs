using EventSourcing.Shared.Exceptions;
using EventSourcing.Shared.Models;
using IdentityModule.Shared;
using MemoryModule.Domain.Events;
using MemoryModule.Domain.Models;
using ProjectModule.Shared;

namespace MemoryModule.Domain.Tests;

[Collection("Memory definitions")]
public sealed class SandboxSessionStartedTests
{
    private static readonly Guid Id = Guid.NewGuid();

    [Fact]
    public async Task Creates_a_session_with_its_owner_and_no_prompts()
    {
        var store = new MemoryTestStore();
        var id = AggregateId.New();

        await store.Append(id, Started(Id, Id, Id, Id));

        var memory = await store.Read(id);
        Assert.Equal((new ThreadId(Id), new ProjectId(Id), new SandboxId(Id), new UserId(Id)),
            (memory.ThreadId, memory.ProjectId, memory.SandboxId, memory.AgentId));
        Assert.Empty(memory.ChatPrompts);
    }

    public static TheoryData<bool, Guid, Guid, Guid, Guid> Rejected => new()
    {
        { true, Id, Id, Id, Id },
        { false, Guid.Empty, Id, Id, Id },
        { false, Id, Guid.Empty, Id, Id },
        { false, Id, Id, Guid.Empty, Id },
        { false, Id, Id, Id, Guid.Empty }
    };

    [Theory]
    [MemberData(nameof(Rejected))]
    public async Task An_existing_session_or_a_missing_id_writes_nothing(
        bool exists, Guid thread, Guid project, Guid sandbox, Guid agent)
    {
        var store = new MemoryTestStore();
        var id = AggregateId.New();
        if (exists)
            await store.Append(id, new CodexCommentaryRecordedV1(
                new ThreadId(Guid.NewGuid()), new PromptId(Guid.NewGuid()), "item", "Checking"));
        var count = store.Written.Count;

        await Assert.ThrowsAsync<EventValidationException>(() =>
            store.Append(id, Started(thread, project, sandbox, agent)));

        Assert.Equal(count, store.Written.Count);
    }

    private static SandboxSessionStartedV1 Started(Guid thread, Guid project, Guid sandbox, Guid agent) =>
        new(new ThreadId(thread), new ProjectId(project), new SandboxId(sandbox), new UserId(agent));
}
