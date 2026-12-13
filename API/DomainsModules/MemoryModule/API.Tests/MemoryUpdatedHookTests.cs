using EventSourcing.Shared.Models;
using MemoryModule.API.Hooks;
using MemoryModule.API.Hubs;
using MemoryModule.Domain.Events;
using MemoryModule.Domain.Models;
using Microsoft.AspNetCore.SignalR;
using System.Text.Json;
using StateMachineIds = SharedModule.Constants.StateMachineIds;

namespace MemoryModule.API.Tests;

public sealed class MemoryUpdatedHookTests
{
    [Fact]
    public async Task Execute_sends_the_memory_id_to_the_memory_group()
    {
        var memoryId = Guid.Parse("22222222-2222-2222-2222-222222222222");
        var hub = new RecordingHubContext();
        var payload = EventPayload.Create(
            EventExecutor.FromDatabaseGuid(Guid.NewGuid()),
            AggregateId.FromDatabaseGuid(memoryId),
            StateMachineIds.Memory,
            new ClaudeToolCallRecordedV1(
                new ThreadId(Guid.NewGuid()),
                new PromptId(Guid.NewGuid()),
                "Read",
                "toolu_1",
                JsonSerializer.SerializeToElement(new { })
            )
        );

        await new MemoryUpdatedHook(hub).Execute(payload);

        var sent = Assert.Single(hub.Sent);
        Assert.Equal($"memory:{memoryId}", sent.Group);
        Assert.Equal(MemoryHub.UpdatedMethod, sent.Method);
        Assert.Equal([memoryId], sent.Arguments);
    }

    private sealed record SentMessage(string Group, string Method, object?[] Arguments);

    private sealed class RecordingHubContext : IHubContext<MemoryHub>
    {
        private readonly RecordingHubClients _clients = new();

        public List<SentMessage> Sent => _clients.Sent;

        public IHubClients Clients => _clients;

        public IGroupManager Groups => throw new NotSupportedException();
    }

    private sealed class RecordingHubClients : IHubClients
    {
        public List<SentMessage> Sent { get; } = [];

        public IClientProxy Group(string groupName) => new GroupProxy(Sent, groupName);

        public IClientProxy All => throw new NotSupportedException();

        public IClientProxy AllExcept(IReadOnlyList<string> excludedConnectionIds) =>
            throw new NotSupportedException();

        public IClientProxy Client(string connectionId) => throw new NotSupportedException();

        public IClientProxy Clients(IReadOnlyList<string> connectionIds) =>
            throw new NotSupportedException();

        public IClientProxy GroupExcept(string groupName, IReadOnlyList<string> excludedConnectionIds) =>
            throw new NotSupportedException();

        public IClientProxy Groups(IReadOnlyList<string> groupNames) =>
            throw new NotSupportedException();

        public IClientProxy User(string userId) => throw new NotSupportedException();

        public IClientProxy Users(IReadOnlyList<string> userIds) => throw new NotSupportedException();
    }

    private sealed class GroupProxy(List<SentMessage> sent, string group) : IClientProxy
    {
        public Task SendCoreAsync(string method, object?[] args, CancellationToken cancellationToken = default)
        {
            sent.Add(new SentMessage(group, method, args));
            return Task.CompletedTask;
        }
    }
}
